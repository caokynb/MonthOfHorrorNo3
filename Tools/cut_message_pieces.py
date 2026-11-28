"""Cut a message/letter image into puzzle pieces with transparent backgrounds.

Usage examples:
    python Tools/cut_message_pieces.py Assets/Assets/Messages/Message1/Message1.png -n 4 -o Assets/Assets/Messages/Message1/parts
    python Tools/cut_message_pieces.py Assets/Assets/Messages/Message2/Message2.png -n 6 --style torn --seed 12
    python Tools/cut_message_pieces.py Assets/Assets/Messages/Message1/Message1.png -n 4 --crop --preview
"""

from __future__ import annotations

import argparse
import json
import math
from pathlib import Path
from typing import Literal

import numpy as np
from PIL import Image


CutStyle = Literal["torn", "voronoi", "grid"]


def _best_grid(n: int, width: int, height: int) -> tuple[int, int]:
    """Choose (cols, rows) >= n with cell aspect ratio closest to square."""
    target_ratio = width / max(1, height)
    best_cols, best_rows = 1, n
    best_score = float("inf")

    for cols in range(1, n + 1):
        rows = math.ceil(n / cols)
        empty_slots = cols * rows - n
        cell_ratio = (width / cols) / max(1.0, height / rows)
        aspect_penalty = abs(math.log(max(cell_ratio, 1e-4)))
        score = aspect_penalty + empty_slots * 0.35 + abs((cols / rows) - target_ratio) * 0.05
        if score < best_score:
            best_score = score
            best_cols, best_rows = cols, rows

    return best_cols, best_rows


def _generate_seeds(
    n: int,
    bbox: tuple[int, int, int, int],
    rng: np.random.Generator,
    jitter: float = 0.28,
) -> np.ndarray:
    """Generate n well-distributed seed points (y, x) inside bbox."""
    x0, y0, x1, y1 = bbox
    bw = max(1, x1 - x0)
    bh = max(1, y1 - y0)
    cols, rows = _best_grid(n, bw, bh)

    cell_w = bw / cols
    cell_h = bh / rows

    cells = [(r, c) for r in range(rows) for c in range(cols)]
    if len(cells) > n:
        indices = rng.choice(len(cells), size=n, replace=False)
        cells = [cells[i] for i in sorted(indices)]

    seeds = []
    for r, c in cells:
        cx = x0 + (c + 0.5) * cell_w
        cy = y0 + (r + 0.5) * cell_h
        jx = rng.uniform(-jitter, jitter) * cell_w
        jy = rng.uniform(-jitter, jitter) * cell_h
        seeds.append((np.clip(cy + jy, y0, y1 - 1), np.clip(cx + jx, x0, x1 - 1)))

    return np.asarray(seeds, dtype=np.float32)


def _fractal_noise_2d(
    height: int,
    width: int,
    rng: np.random.Generator,
    octaves: tuple[tuple[int, float], ...] = ((6, 0.55), (16, 0.30), (40, 0.15)),
) -> np.ndarray:
    """Create normalized [-1, 1] 2D multi-octave noise using PIL bilinear upsampling."""
    acc = np.zeros((height, width), dtype=np.float32)
    weight_sum = 0.0

    for grid_res, weight in octaves:
        gh = max(2, grid_res)
        gw = max(2, int(round(grid_res * (width / max(1, height)))))
        base = rng.uniform(-1.0, 1.0, size=(gh, gw)).astype(np.float32)
        img = Image.fromarray(base, mode="F").resize((width, height), resample=Image.Resampling.BILINEAR)
        acc += np.asarray(img, dtype=np.float32) * weight
        weight_sum += weight

    if weight_sum > 0:
        acc /= weight_sum
    max_abs = float(np.max(np.abs(acc)))
    if max_abs > 1e-6:
        acc /= max_abs
    return acc


def compute_piece_labels(
    width: int,
    height: int,
    num_pieces: int,
    style: CutStyle,
    jaggedness: float,
    seed: int,
    active_bbox: tuple[int, int, int, int],
) -> np.ndarray:
    """Partition the (height, width) canvas into num_pieces watertight region labels [0..num_pieces-1]."""
    rng = np.random.default_rng(seed)

    yy, xx = np.mgrid[0:height, 0:width].astype(np.float32)

    if style == "torn" and jaggedness > 0.0:
        # Domain-warp coordinates with multi-octave noise for jagged paper-tear edges
        # without ever leaving gaps or overlaps between pieces.
        dx = _fractal_noise_2d(height, width, rng, octaves=((5, 0.45), (14, 0.35), (38, 0.20)))
        dy = _fractal_noise_2d(height, width, rng, octaves=((5, 0.45), (14, 0.35), (38, 0.20)))
        # Add sharp high-frequency tooth ridges for realistic paper tear
        teeth_x = _fractal_noise_2d(height, width, rng, octaves=((75, 1.0),))
        teeth_y = _fractal_noise_2d(height, width, rng, octaves=((75, 1.0),))
        wx = xx + dx * jaggedness + teeth_x * (jaggedness * 0.28)
        wy = yy + dy * jaggedness + teeth_y * (jaggedness * 0.28)
    else:
        wx = xx
        wy = yy

    if style == "grid":
        cols, rows = _best_grid(num_pieces, width, height)
        col_idx = np.clip((wx / max(1.0, width) * cols).astype(np.int32), 0, cols - 1)
        row_idx = np.clip((wy / max(1.0, height) * rows).astype(np.int32), 0, rows - 1)
        labels = row_idx * cols + col_idx
        # Clamp excess grid cells if cols * rows > num_pieces
        labels = np.minimum(labels, num_pieces - 1)
        return labels

    seeds = _generate_seeds(num_pieces, active_bbox, rng)
    best_dist = np.full((height, width), np.inf, dtype=np.float32)
    labels = np.zeros((height, width), dtype=np.int32)

    for idx, (sy, sx) in enumerate(seeds):
        dist = (wy - sy) ** 2 + (wx - sx) ** 2
        mask = dist < best_dist
        best_dist[mask] = dist[mask]
        labels[mask] = idx

    if style == "torn":
        labels = _keep_largest_component_per_label(labels, num_pieces)

    return labels


def _keep_largest_component_per_label(labels: np.ndarray, num_pieces: int) -> np.ndarray:
    """Ensure every piece label forms a single connected region without detached islands."""
    from collections import deque

    h, w = labels.shape
    out = labels.copy()
    visited = np.zeros((h, w), dtype=bool)
    neighbors = ((-1, 0), (1, 0), (0, -1), (0, 1))

    # Find connected components; only small detached islands get reassigned
    components_by_label: dict[int, list[list[tuple[int, int]]]] = {i: [] for i in range(num_pieces)}

    for sy in range(h):
        for sx in range(w):
            if visited[sy, sx]:
                continue
            lbl = int(out[sy, sx])
            comp: list[tuple[int, int]] = []
            queue = deque([(sy, sx)])
            visited[sy, sx] = True
            while queue:
                y, x = queue.popleft()
                comp.append((y, x))
                for dy, dx in neighbors:
                    ny, nx = y + dy, x + dx
                    if 0 <= ny < h and 0 <= nx < w and not visited[ny, nx] and int(out[ny, nx]) == lbl:
                        visited[ny, nx] = True
                        queue.append((ny, nx))
            components_by_label.setdefault(lbl, []).append(comp)

    # Reassign every non-largest component to the most common adjacent label
    for lbl, comps in components_by_label.items():
        if len(comps) <= 1:
            continue
        comps.sort(key=len, reverse=True)
        for island in comps[1:]:
            adj_counts: dict[int, int] = {}
            for y, x in island:
                for dy, dx in neighbors:
                    ny, nx = y + dy, x + dx
                    if 0 <= ny < h and 0 <= nx < w:
                        nlbl = int(out[ny, nx])
                        if nlbl != lbl:
                            adj_counts[nlbl] = adj_counts.get(nlbl, 0) + 1
            if adj_counts:
                target_lbl = max(adj_counts, key=adj_counts.__getitem__)
                for y, x in island:
                    out[y, x] = target_lbl

    return out


def cut_image_into_pieces(
    input_path: Path,
    output_dir: Path,
    num_pieces: int = 4,
    style: CutStyle = "torn",
    jaggedness: float = 22.0,
    seed: int = 42,
    crop: bool = False,
    crop_padding: int = 2,
    prefix: str = "part",
    save_preview: bool = True,
) -> dict:
    """Cut input_path into num_pieces transparent RGBA PNGs and return metadata."""
    img = Image.open(input_path).convert("RGBA")
    width, height = img.size
    rgba = np.asarray(img, dtype=np.uint8)

    alpha_bbox = img.getbbox()
    if alpha_bbox is None:
        raise ValueError(f"Input image '{input_path}' is completely transparent.")

    labels = compute_piece_labels(
        width=width,
        height=height,
        num_pieces=num_pieces,
        style=style,
        jaggedness=jaggedness,
        seed=seed,
        active_bbox=alpha_bbox,
    )

    output_dir.mkdir(parents=True, exist_ok=True)
    pieces_meta = []

    for idx in range(num_pieces):
        piece_mask = (labels == idx) & (rgba[..., 3] > 0)
        if not np.any(piece_mask):
            continue

        piece_rgba = np.zeros_like(rgba)
        piece_rgba[piece_mask] = rgba[piece_mask]

        if crop:
            ys, xs = np.where(piece_mask)
            x0 = max(0, int(xs.min()) - crop_padding)
            y0 = max(0, int(ys.min()) - crop_padding)
            x1 = min(width, int(xs.max()) + 1 + crop_padding)
            y1 = min(height, int(ys.max()) + 1 + crop_padding)
            out_arr = piece_rgba[y0:y1, x0:x1]
            # Unity RectTransform anchoredPosition relative to canvas center (Y-up)
            cx = (x0 + x1) * 0.5 - width * 0.5
            cy = height * 0.5 - (y0 + y1) * 0.5
            out_w, out_h = x1 - x0, y1 - y0
        else:
            out_arr = piece_rgba
            cx, cy = 0.0, 0.0
            out_w, out_h = width, height

        out_name = f"{prefix}{len(pieces_meta) + 1}.png"
        out_path = output_dir / out_name
        Image.fromarray(out_arr, mode="RGBA").save(out_path)

        pieces_meta.append(
            {
                "file": out_name,
                "size": [out_w, out_h],
                "unityAnchoredPosition": [round(cx, 2), round(cy, 2)],
                "pixelCount": int(np.count_nonzero(piece_mask)),
            }
        )

    if save_preview:
        preview = rgba.copy()
        # Highlight seam pixels where neighboring labels differ
        seam = np.zeros((height, width), dtype=bool)
        seam[:-1, :] |= labels[:-1, :] != labels[1:, :]
        seam[:, :-1] |= labels[:, :-1] != labels[:, 1:]

        # Tint each piece lightly so regions are easy to distinguish
        palette = np.array(
            [
                [235, 95, 95],
                [95, 185, 235],
                [110, 210, 120],
                [240, 190, 80],
                [195, 120, 235],
                [245, 135, 75],
                [95, 215, 200],
                [230, 115, 180],
            ],
            dtype=np.float32,
        )
        tint = palette[labels % len(palette)]
        blended = preview[..., :3].astype(np.float32) * 0.80 + tint * 0.20
        preview[..., :3] = np.clip(blended, 0, 255).astype(np.uint8)
        preview[seam, :3] = [220, 30, 30]
        preview[seam, 3] = 255
        Image.fromarray(preview, mode="RGBA").save(output_dir / "_preview.png")

    result = {
        "source": str(input_path),
        "sourceSize": [width, height],
        "numPiecesRequested": num_pieces,
        "numPiecesCreated": len(pieces_meta),
        "style": style,
        "jaggedness": jaggedness,
        "seed": seed,
        "cropped": crop,
        "pieces": pieces_meta,
    }
    if crop:
        (output_dir / "_layout.json").write_text(json.dumps(result, indent=2), encoding="utf-8")
    return result


def main() -> None:
    parser = argparse.ArgumentParser(
        description="Cut a message image into transparent PNG pieces for Unity PaperAssemblyController."
    )
    parser.add_argument("input", type=Path, help="Path to source image (PNG, JPG, etc.).")
    parser.add_argument("-n", "--pieces", type=int, default=4, help="Number of pieces (default: 4).")
    parser.add_argument(
        "-o",
        "--output-dir",
        type=Path,
        default=None,
        help="Output folder (default: <input_folder>/cut_parts).",
    )
    parser.add_argument(
        "--style",
        choices=("torn", "voronoi", "grid"),
        default="torn",
        help="Cut style: torn (jagged paper edges), voronoi (straight polygons), grid (default: torn).",
    )
    parser.add_argument(
        "--jaggedness",
        type=float,
        default=22.0,
        help="Tear amplitude in pixels for 'torn' style (default: 22.0).",
    )
    parser.add_argument("--seed", type=int, default=42, help="Random seed (default: 42).")
    parser.add_argument(
        "--crop",
        action="store_true",
        help="Crop each piece to its tight bounding box and output Unity anchoredPositions to _layout.json.",
    )
    parser.add_argument("--prefix", default="part", help="Output filename prefix (default: part).")
    parser.add_argument("--no-preview", action="store_true", help="Skip generating _preview.png.")

    args = parser.parse_args()
    if args.pieces < 2:
        parser.error("--pieces must be at least 2.")

    out_dir = args.output_dir or (args.input.parent / "cut_parts")
    summary = cut_image_into_pieces(
        input_path=args.input,
        output_dir=out_dir,
        num_pieces=args.pieces,
        style=args.style,
        jaggedness=args.jaggedness,
        seed=args.seed,
        crop=args.crop,
        prefix=args.prefix,
        save_preview=not args.no_preview,
    )
    print(json.dumps(summary, indent=2, ensure_ascii=False))


if __name__ == "__main__":
    main()
