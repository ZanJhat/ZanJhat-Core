# Hệ thống Command Block (ZanJhat Core)

Khối `CommandBlock` trong **ZanJhat Core** mô phỏng đầy đủ cơ chế thực thi lệnh của **Minecraft Java & Bedrock** và giao diện chỉnh sửa chuẩn **Minecraft Bedrock Edition**, chạy trực tiếp trên hệ thống lệnh Brigadier (`CommandManager` / `SubsystemConsole`) của Survivalcraft 2 API `1.9.5.1`.

## 1. Cấu trúc tệp

- `ZanJhatCore/Block/CommandBlock.cs`: Định nghĩa khối lập phương 6 hướng xoay, 3 loại (`Impulse`, `Repeating`, `Chain`), trạng thái `Conditional`, triển khai `IElectricElementBlock` (nhận điện 6 mặt) và sửa chỉ số texture trên `CoreTextures.png`.
- `ZanJhatCore/Data/CommandBlockData.cs`: Lưu trữ dữ liệu bền vững & runtime cho từng tọa độ khối (`Command`, `HoverNote`, `AlwaysActive`, `TrackOutput`, `LastOutput`, `SuccessCount`, `ConditionMet`, `ExecuteOnFirstTick`, `TickDelay`, `IsPowered`, `MovingBlock`).
- `ZanJhatCore/ElectricElement/CommandBlockElectricElement.cs`: Phần tử điện 6 mặt nối trực tiếp vào `SubsystemElectricity` để phát hiện tín hiệu cao/thấp (`CalculateHighInputsCount() > 0`).
- `ZanJhatCore/Subsystem/SubsystemCommandBlockBehavior.cs`: Subsystem quản lý lưu/tải thế giới (`ValuesDictionary`), nhịp tick chuẩn Minecraft (20 TPS = `0.05s`/tick), thực thi Impulse/Repeat/Chain, kiểm tra Conditional, chống lặp vô hạn cùng tick, hỗ trợ Piston (`MovingBlock`), và vẽ `Hover Note` 3D phía trên khối.
- `Content/Assets/Dialogs/EditCommandBlockDialog.xml` & `ZanJhatCore/Dialog/EditCommandBlockDialog.cs`: Giao diện chỉnh sửa chuẩn Minecraft Bedrock 2 cột, tích hợp gợi ý Brigadier Autocomplete trực tiếp, chèn tọa độ khối (`Pos`), và mở rộng vùng nhập (`+`).
- `Content/ZC-BlocksData.csv` & `Content/ZC-Subsystem.xdb`: Đăng ký `CommandBlockBehavior` và bật `DefaultIsInteractive = TRUE`.

## 2. Cơ chế hoạt động

1. **Block Type (Loại khối)**
   - **Impulse** (Cam): Chạy 1 lần khi nhận xung điện cạnh lên (`Needs Electric`), hoặc chạy 1 lần ngay khi chuyển sang `Always Active`.
   - **Chain** (Xanh ngọc): Chỉ chạy khi khối Command Block đứng trước trỏ mũi tên vào nó kết thúc lượt thực thi (và bản thân khối Chain đang `Always Active` hoặc có điện). Chuỗi hỗ trợ rẽ hướng tự do tối đa `65536` bước và tự ngắt nếu gặp vòng lặp trong cùng 1 tick.
   - **Repeat** (Tím): Lặp liên tục theo nhịp 20 TPS (hoặc theo `Delay in Ticks`) miễn là đang `Always Active` hoặc có tín hiệu điện.
2. **Condition (Điều kiện)**
   - **Unconditional**: Luôn thực thi không phụ thuộc khối phía sau.
   - **Conditional**: Chỉ thực thi khi khối Command Block nằm ngay phía sau (mặt đối diện mặt Front) có `SuccessCount > 0`. Nếu không thỏa, `SuccessCount` của khối hiện tại được đặt về `0`.
3. **Electric & Độ trễ**
   - **Needs Electric / Always Active**: Điều khiển việc yêu cầu tín hiệu điện 6 mặt hay tự kích hoạt.
   - **Delay in Ticks**: Độ trễ tính bằng tick Minecraft (`20 ticks = 1 giây`), hỗ trợ cho cả Impulse, Repeat và Chain.
   - **Execute on First Tick**: Khi bật, khối Repeat có `Delay in Ticks > 0` sẽ chạy ngay ở tick đầu tiên khi kích hoạt, sau đó mới chờ đủ số tick trễ cho các chu kỳ tiếp theo.
4. **Hover Note & Previous Output**
   - **Hover Note**: Hiển thị biển tên nổi 3D phía trên khối trong phạm vi 12 ô và làm tên nguồn thực thi (`CommandSource.Name`).
   - **Previous Output**: Khi bật, ghi lại kết quả/lỗi lần chạy gần nhất kèm dấu thời gian `[HH:mm:ss]`. Khối Repeat chỉ đồng bộ lại lên Console khi nội dung đầu ra thay đổi để tránh spam log.

## 3. Lưu ý tương thích API

- Để tắt/bật Command Block toàn cục từ mod khác hoặc lệnh hệ thống: `SubsystemCommandBlockBehavior.CommandBlocksEnabled`.
- Để tắt/bật phản hồi lên Console: `SubsystemCommandBlockBehavior.SendCommandFeedback`.
- Nút **X** ở góc trên phải hộp thoại lưu thay đổi và đóng (chuẩn Bedrock); nút **Cancel** hủy toàn bộ chỉnh sửa.
