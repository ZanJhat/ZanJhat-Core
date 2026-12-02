using Engine;
using Game;

namespace ZanJhat.Core
{
    /// <summary>
    /// Dữ liệu trạng thái bền vững và runtime của một khối Command Block tại tọa độ <see cref="Point" />.
    /// Kết hợp đầy đủ thuộc tính của Minecraft Java (BaseCommandBlock / CommandBlockEntity)
    /// và Minecraft Bedrock (HoverNote, ExecuteOnFirstTick, TickDelay).
    /// </summary>
    public class CommandBlockData
    {
        public Point3 Point;

        public MovingBlock MovingBlock;

        /// <summary>Chuỗi lệnh cần thực thi (có thể có hoặc không có tiền tố '/').</summary>
        public string Command = string.Empty;

        /// <summary>Ghi chú nổi phía trên khối (Hover Note trên Bedrock / CustomName trên Java).</summary>
        public string HoverNote = string.Empty;

        /// <summary>Chế độ Electric: <c>true</c> = Always Active, <c>false</c> = Needs Electric.</summary>
        public bool AlwaysActive;

        /// <summary>Bật/tắt lưu đầu ra lần thực thi gần nhất (Previous Output).</summary>
        public bool TrackOutput = true;

        /// <summary>Kết quả đầu ra của lần thực thi gần nhất (kèm dấu thời gian [HH:mm:ss]).</summary>
        public string LastOutput = string.Empty;

        /// <summary>Số lượng thực thi thành công của lần chạy gần nhất (dùng cho Conditional).</summary>
        public int SuccessCount;

        /// <summary>Kết quả kiểm tra điều kiện Conditional ở lần kích hoạt gần nhất.</summary>
        public bool ConditionMet;

        /// <summary>
        /// Thực thi ngay ở tick đầu tiên khi kích hoạt (Bedrock: Execute on First Tick),
        /// thay vì chờ hết <see cref="TickDelay" /> mới chạy lần đầu.
        /// </summary>
        public bool ExecuteOnFirstTick;

        /// <summary>Độ trễ giữa các lần thực thi tính theo tick Minecraft (1 tick = 0.05s, 20 TPS).</summary>
        public int TickDelay;

        /// <summary>Trạng thái đang có tín hiệu điện (Electric) cấp vào khối.</summary>
        public bool IsPowered;

        /// <summary>Trạng thái có đang ở chế độ hoạt động (dùng để phát hiện chuyển đổi tắt -> bật ở Repeating).</summary>
        public bool WasActive;

        /// <summary>Cờ đang chờ đếm ngược <see cref="DelayCounter" /> để thực thi cho khối Impulse.</summary>
        public bool PendingExecution;

        /// <summary>Cờ đang chờ đếm ngược <see cref="DelayCounter" /> để tiếp tục chuỗi cho khối Chain có TickDelay &gt; 0.</summary>
        public bool PendingChainExecution;

        /// <summary>Bộ đếm ngược số tick còn lại trước lần thực thi kế tiếp.</summary>
        public int DelayCounter;

        /// <summary>Tick gần nhất khối này đã thực thi (chống vòng lặp vô hạn trong cùng 1 tick).</summary>
        public long LastExecutionTick = -1L;

        /// <summary>Đầu ra thô gần nhất đã gửi lên Console (tránh spam trùng lặp ở khối Repeating).</summary>
        public string LastMirroredOutput = string.Empty;

        public CommandBlockData Clone()
        {
            return new CommandBlockData
            {
                Point = Point,
                MovingBlock = MovingBlock,
                Command = Command ?? string.Empty,
                HoverNote = HoverNote ?? string.Empty,
                AlwaysActive = AlwaysActive,
                TrackOutput = TrackOutput,
                LastOutput = LastOutput ?? string.Empty,
                SuccessCount = SuccessCount,
                ConditionMet = ConditionMet,
                ExecuteOnFirstTick = ExecuteOnFirstTick,
                TickDelay = TickDelay,
                IsPowered = IsPowered,
                WasActive = WasActive,
                PendingExecution = PendingExecution,
                PendingChainExecution = PendingChainExecution,
                DelayCounter = DelayCounter,
                LastExecutionTick = LastExecutionTick,
                LastMirroredOutput = LastMirroredOutput ?? string.Empty
            };
        }
    }
}
