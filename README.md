<div align="center">

# BatchIPServer

**Bulk Windows NIC IP, Gateway, DNS & Network Optimization Utility**  
*Tool cấu hình IP card mạng hàng loạt cho Server & Phòng Net (C# WinForms • .NET Framework 4.8)*

[![Latest Release](https://img.shields.io/github/v/release/iloilee/BatchIPServer_CS?style=flat-square&color=blue)](https://github.com/iloilee/BatchIPServer_CS/releases/latest)
[![Platform](https://img.shields.io/badge/Platform-Windows%2010%2F11%20%7C%20Server%202016--2022-0078D6?style=flat-square&logo=windows)](https://github.com/iloilee/BatchIPServer_CS)
[![Runtime](https://img.shields.io/badge/.NET%20Framework-4.8-512BD4?style=flat-square&logo=dotnet)](https://dotnet.microsoft.com/)
[![Downloads](https://img.shields.io/github/downloads/iloilee/BatchIPServer_CS/total?style=flat-square&color=brightgreen)](https://github.com/iloilee/BatchIPServer_CS/releases)
[![Stars](https://img.shields.io/github/stars/iloilee/BatchIPServer_CS?style=flat-square)](https://github.com/iloilee/BatchIPServer_CS/stargazers)

[English](#english) | [Tiếng Việt](#tieng-viet)
<img width="1436" height="675" alt="image" src="https://github.com/user-attachments/assets/3c1b850e-0779-4185-9086-d4dbe574dd56" />



</div>

---

<a id="english"></a>

## English

**BatchIPServer** is a portable, single-file Windows desktop utility built with C# WinForms (`.NET Framework 4.8`) to bulk-configure multiple physical network adapters (IPs, Gateways, Metrics, DNS, adapter names), detect IP conflicts, apply server network optimizations, and safely roll back changes on Windows 10/11 and Windows Server 2016/2019/2022.

### Quick Download
- Download the standalone **`BatchIPServer.exe`** from [GitHub Releases (Latest)](https://github.com/iloilee/BatchIPServer_CS/releases/latest).
- No installation required — run directly **as Administrator**.

### Key Features

1. **Smart NIC Detection & Management**
   - Automatically filters physical NICs, prioritizing `Up` adapters and high-speed links (`1 Gbps` / `10 Gbps`), with an orange warning for `Up` links running under `1 Gbps` (`100 Mbps` / `10 Mbps`).
   - Detects **Onboard** NICs with a dedicated notice and quick `ncpa.cpl` shortcut.
   - Designate an **Onboard / Primary Server (CCU) NIC** with quick IP presets (`.200`, `.250`, `.254`) synced with the starting IP and custom prefixes (`on200`, `ccu250`, etc.), automatically skipping the primary IP when numbering expansion NICs.
   - Port blinking for physical NIC identification, collapsible NIC hardware column (**Thu gọn NIC** or drag-resize in fullscreen), and a right-click context menu (Set Primary, Blink Port, Copy IP/MAC, Switch to DHCP, Enable/Disable NIC).

2. **Batch IP, Naming & Dual-Gateway**
   - Assign sequential IPs by subnet range (`192.168.1.`, `192.168.254.`, or custom) with ascending (`.200, .201...`) and descending (`.253, .252...`) presets.
   - Automatically rename adapters based on IP with rotating prefixes (`z` → `x` → `c`...) using a 2-phase rename flow to prevent Windows name collisions.
   - Flexible **1 or 2 Gateway** modes: shared single gateway, first NIC only, split half, alternating, or per-NIC manual assignment with custom `Metric`.

3. **Conflict Detection & Diagnostics**
   - Default DNS presets (`8.8.8.8` / `8.8.4.4`) and parallel **ARP (`SendARP`) + Ping** IP conflict detection (catches devices that block ICMP Ping).
   - **Test Ping** button to verify connectivity to **Gateway & `8.8.8.8`** manually or automatically right after Apply.
   - Optional toggle to allow **Ping (`ICMPv4`)** in Windows Firewall.

4. **Server Optimization, Async UI & Safe Rollback**
   - One-click server/cybercafe optimizations: clear legacy IP/Gateway entries, disable **NetBIOS over TCP/IP**, **File and Printer Sharing**, **QoS Packet Scheduler**, **IPv6**, and NIC power saving.
   - Non-blocking asynchronous execution (`Task.Run`) with a bottom status bar & `ProgressBar` during Apply, Rollback, and NIC reload.
   - Automatic pre-Apply configuration backup with timestamped **Rollback** and per-NIC preview.

### Build from Source
1. Open `BatchIPServer.sln` in **Visual Studio** (`.NET Framework 4.8` Desktop Development workload).
2. Select **`Release`** (`Any CPU`) → **Build Solution (`Ctrl + Shift + B`)**.
3. Output binary: `BatchIPServer\bin\Release\BatchIPServer.exe`.

### Automated Releases (GitHub Actions)
Pushing a version tag matching `v*` (e.g. `git tag v1.0.1 && git push origin v1.0.1`) triggers `.github/workflows/release.yml` on `windows-latest` to build the `Release` binary and attach `BatchIPServer.exe` to GitHub Releases.

---

<a id="tieng-viet"></a>

## Tiếng Việt

**BatchIPServer** là công cụ giao diện trực quan (C# WinForms • `.NET Framework 4.8`) giúp cấu hình IP card mạng hàng loạt cho **Server Phòng Net** và máy chủ nhiều cổng mạng trên Windows 10/11, Windows Server 2016/2019/2022.

### Tải nhanh (GitHub Releases)
- Tải file chạy đơn lẻ **`BatchIPServer.exe`** mới nhất tại trang [Releases](https://github.com/iloilee/BatchIPServer_CS/releases/latest) (chỉ 1 file duy nhất, chạy trực tiếp với quyền **Administrator**).

### Tính năng chính

1. **Nhận diện & Quản lý Card mạng thông minh**
   - Tự động lọc card vật lý, ưu tiên hiển thị card `Up` và tốc độ cao (`1 Gbps` / `10 Gbps`), cảnh báo màu cam khi card `Up` chạy dưới `1 Gbps` (`100 Mbps` / `10 Mbps`), hỗ trợ đổi thứ tự và nháy cổng nhận diện NIC.
   - Nhận diện card **Onboard** và hiển thị thông báo riêng, kèm nút mở nhanh `ncpa.cpl`.
   - Chọn **Card Onboard / Card gốc Server (CCU)** để gán IP gốc cố định (preset nhanh `.200`, `.250`, `.254`, đồng bộ theo IP bắt đầu) kèm tiền tố tên riêng (`on200`, `ccu250`...), tự động bỏ qua IP gốc khi đánh số cho các card rời còn lại.
   - Thu gọn/mở rộng cột **Phần cứng NIC** (bằng nút **Thu gọn NIC** hoặc kéo trực tiếp ở chế độ toàn màn hình) và menu chuột phải thao tác nhanh trên từng dòng card mạng (đặt làm Card gốc, nháy cổng, copy IP/MAC, chuyển DHCP, bật/tắt card).

2. **Đặt IP hàng loạt, Đổi tên & Hỗ trợ 2 Gateway**
   - Đặt IP hàng loạt theo dải (`192.168.1.`, `192.168.254.` hoặc tự nhập) với preset tăng dần (`.200, .201...`) và giảm dần (`.253, .252...`).
   - Đổi tên card theo IP kèm xoay vòng tiền tố (`z` → `x` → `c`...) và đổi tên 2 pha chống lỗi trùng tên Windows.
   - Hỗ trợ **1 hoặc 2 Gateway** linh hoạt (chung 1 Gateway, chỉ card đầu, chia nửa, xen kẽ, hoặc chỉnh tay từng card + `Metric`).

3. **Kiểm tra trùng IP & Chẩn đoán mạng**
   - Cấu hình DNS mặc định `8.8.8.8` / `8.8.4.4`, kiểm tra trùng IP song song bằng **ARP (`SendARP`) + Ping** (phát hiện cả thiết bị chặn Ping).
   - Nút **Test Ping mạng** kiểm tra thông **Gateway & `8.8.8.8`** (chủ động hoặc tự động ngay sau khi Apply) và tùy chọn **Mở Ping (`ICMPv4`) trên Windows Firewall**.

4. **Tối ưu Server, Giao diện mượt & Rollback an toàn**
   - Tùy chọn tối ưu server phòng net: xóa IP/Gateway cũ, tắt **NetBIOS over TCP/IP**, tắt **File and Printer Sharing**, tắt **QoS Packet Scheduler**, tắt **IPv6**, tắt tiết kiệm điện NIC.
   - Thực thi bất đồng bộ (`Task.Run`) kèm thanh trạng thái & tiến trình (`ProgressBar`) ở đáy cửa sổ, giữ giao diện mượt mà không bị đơ khi Apply/Rollback/Tải lại NIC.
   - Tự động sao lưu cấu hình trước khi Apply và hỗ trợ **Rollback** từ danh sách mốc sao lưu theo thời gian (kèm xem trước chi tiết từng card).

### Yêu cầu & Build từ mã nguồn
- **Visual Studio** (hỗ trợ `.NET Framework 4.8` Desktop Development).
- Mở `BatchIPServer.sln` → chọn cấu hình **`Release`** (`Any CPU`) → **Build Solution (`Ctrl + Shift + B`)**.
- File chạy đơn lẻ đầu ra nằm tại `BatchIPServer\bin\Release\BatchIPServer.exe`.

### Phát hành bản mới tự động (GitHub Actions)
Mỗi khi tạo và push tag dạng `v*` (ví dụ `git tag v1.0.1 && git push origin v1.0.1`), workflow `.github/workflows/release.yml` sẽ tự động build bản `Release` trên `windows-latest` và đính kèm `BatchIPServer.exe` lên GitHub Releases.
