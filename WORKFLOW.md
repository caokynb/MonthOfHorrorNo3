# WORKFLOW - QUY TRÌNH LÀM VIỆC DỰ ÁN (Unity 6 - Month of Horror #3)

Tài liệu này quy định vai trò, chuẩn kỹ thuật, bộ công cụ Ponytail + Unity Skills và quy trình phối hợp giữa User và AI Agent trong suốt dự án game jam.

---

## 1. Phân chia vai trò (Roles & Responsibilities)

* **AI Agent (Lập trình & Kiến trúc):**
  * Phụ trách toàn bộ C# scripts, shaders và tooling theo quy tắc trong `AGENTS.md` (**Ponytail `full`** + **Unity 6 Formal Verification**).
  * **Discuss Before Coding:** Khi User brainstorming hoặc hỏi hướng đi (*"tôi nghĩ là..."*), chỉ phân tích phương án; chỉ tạo/sửa code sau khi User xác nhận làm.
  * **Kiểm tra seam & build:** Với hệ thống có trạng thái, UI tương tác hoặc vật lý, rà soát đủ 6 tiêu chí (*State, Transitions, Preconditions, Postconditions, Invariants, Liveness*), đọc caller/callee cùng frame, và chạy `dotnet build Assembly-CSharp.csproj` sau lần sửa C# cuối cùng.
  * **Không tự ý `git commit` / `git push`:** Chỉ được chạy lệnh kiểm tra (`git status`, `git diff`, `git log`).
  * **Báo cáo trung thực & bàn giao rõ ràng:** Kết thúc phản hồi bằng phần chưa kiểm tra/rủi ro (theo Ponytail) và Handover Checklist bên dưới khi có thao tác Unity Editor.

* **User (Game Design / Scene / Asset / Testing):**
  * Phụ trách thao tác Unity Editor (Scene View, Hierarchy, gắn Component, kéo reference Inspector, chỉnh thông số serialized fields).
  * Import và quản lý asset (3D, sprites, materials, audio, prefabs), kiểm thử trực tiếp trong Play Mode, và thực hiện `git commit` / `git push`.

---

## 2. Tiêu chuẩn Kỹ thuật & Phong cách Code (Ponytail `full` + Unity 6)

* **Môi trường:**
  * Engine: **Unity 3D `6000.5.8f1` (Unity 6)**, **URP** (`17.5.0`), **New Input System** (`1.20.0`).
* **Thực dụng & YAGNI (ưu tiên code gọn, không over-engineer):**
  * Giải quyết trọn vẹn bài toán với ít code mới nhất: ưu tiên tái sử dụng script/helper có sẵn (`GameEvents`, `IInteractable`, `IInteractableFocus`), API chuẩn của Unity/C# hoặc package đã cài trước khi viết mới.
  * **Trách nhiệm rõ ràng, không tách thừa:** Giữ nguyên cấu trúc `Assets/Scripts/` (`Core`, `Controllers`, `Environment`, `Interaction`, `Interfaces`, `Managers`, `Rendering`, `UI`). Chỉ tạo interface/abstraction mới khi có nhiều implementation hoặc seam thật sự cần; không tạo wrapper, factory, hay `ScriptableObject` cho duy nhất 1 trường hợp.
  * Xóa dead code thay vì bọc thêm lớp trung gian.
* **Quy chuẩn C# Unity:**
  * Dùng `[SerializeField] private` cho biến cần chỉnh trên Inspector; không mở `public` field bừa bãi.
  * Đặt tên nhất quán: `PascalCase` (Class/Method/Property), `camelCase` (local/tham số), `_camelCase` (private field).
  * **Comment & Nợ kỹ thuật (`shortcut:`):** Ưu tiên code tự tường minh; chỉ comment 1 dòng giải thích *tại sao* khi logic không tự nói lên được. Nếu cố tình dùng giải pháp rút gọn có giới hạn biết trước để chạy kịp game jam, ghi đúng mẫu `// shortcut: <giới hạn>, <khi nào cần nâng cấp>` để gom kiểm tra qua `/ponytail-debt`.
* **Không bao giờ cắt bỏ (Never Cut):**
  * Guard `null`/lifecycle (`OnDisable`), `texture.isReadable`, precondition của mode tương tác, xử lý chống kẹt (liveness), Forward+/Input System invariants và an toàn dữ liệu.
  * Logic không tầm thường (thuật toán, state math, parser, bounds) nên kèm test nhỏ (`com.unity.test-framework`) hoặc `Debug.Assert` tự kiểm khi phù hợp.

---

## 3. Công cụ & Bộ lệnh Hỗ trợ (Ponytail + Unity Skills + Subagents)

* **Ponytail Commands (Global Plugin):**
  * `/ponytail [lite | full | ultra | off]` — Chuyển mức Ponytail trong phiên (mặc định dự án là `full`).
  * `/ponytail-review [mục tiêu]` — Review diff (lỗi logic, seam bị gãy, bảo mật, code thừa) trước khi commit.
  * `/ponytail-audit` — Rà soát toàn bộ codebase, xếp hạng vấn đề cần xử lý trước.
  * `/ponytail-debt` — Thu thập toàn bộ comment `shortcut:` thành bảng theo dõi nợ kỹ thuật.
  * `/ponytail-gain` & `/ponytail-help` — Xem bảng tham chiếu nhanh các lệnh.
* **Unity Skills & CLI:** Tra cứu skill phù hợp trong `.agents/skills/` trước khi xử lý bài toán Unity chuyên sâu; dùng `unity.exe` (`unity status`, `unity command`) khi thao tác với Editor đang mở.
* **Subagents (khi cần):** Chỉ tách subagent cho việc nghiên cứu độc lập hoặc tác vụ lớn nhiều bước (ví dụ `research`, `browser` tra tài liệu/game tham khảo), phân rõ phạm vi để không sửa chồng chéo file.

---

## 4. Quy trình Bàn giao & Kết thúc Phản hồi (Handover Protocol)

Mỗi khi hoàn thành tác vụ có thay đổi code/asset, AI Agent kết thúc ngắn gọn với:

1. **Kiểm chứng & Rủi ro:**
   * Kết quả `dotnet build Assembly-CSharp.csproj` (hoặc ghi chú nếu file `.cs` mới chờ Unity tái tạo `.csproj`).
   * Phần chưa kiểm tra (ví dụ: chưa chạy Play Mode trong Unity Editor) và rủi ro/giới hạn (`shortcut:`) nếu có.
2. **Checklist thao tác Unity Editor cho User (khi cần):**
   * **File tạo mới / chỉnh sửa:** Đường dẫn các file C#, shader hoặc asset liên quan.
   * **Scene / Hierarchy:** GameObject cần tạo, layer/tag, script/component cần gắn.
   * **Inspector:** Reference cần kéo thả và thông số khởi đầu khuyến nghị.
   * **Kiểm thử (Testing steps):** Các bước chạy Play Mode ngắn gọn và kết quả kỳ vọng.

---

## 5. Git & Bảo trì Tài liệu

* **Git Protocol:** Agent chỉ đọc trạng thái (`git status`, `git diff`, `git log`); mọi lệnh `git commit` và `git push` do User thực hiện.
* **Phân định tài liệu gốc:**
  * `README.md`: Game Design Document (GDD) của *Echoes of the Endless Deep*.
  * `AGENTS.md`: Quy tắc luôn nạp cho AI Agent (Ponytail `full`, Unity Skills, Unity 6 Formal Verification).
  * `WORKFLOW.md`: Quy trình phối hợp User–Agent (cập nhật ngay khi thay đổi quy ước làm việc).
