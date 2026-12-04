using Engine;
using Game;

namespace ZanJhat.Core
{
    // Trạng thái bền vững & runtime của một Command Block, được điều khiển bởi SubsystemCommandBlockBehavior.
    public class CommandBlockData
    {
        public Point3 Point;

        public MovingBlock MovingBlock;

        public string Command = string.Empty;

        public string HoverNote = string.Empty;

        // true = Always Active, false = Needs Electric (CommandBlockElectricElement)
        public bool AlwaysActive;

        public bool TrackOutput = true;

        public string LastOutput = string.Empty;

        // Khối Conditional kế tiếp kiểm tra SuccessCount > 0 của khối đứng ngay phía sau
        public int SuccessCount;

        public bool ConditionMet;

        // Chạy ngay ở tick đầu tiên khi kích hoạt thay vì chờ hết TickDelay (chuẩn Bedrock)
        public bool ExecuteOnFirstTick;

        // Độ trễ tính theo tick 20 TPS (1 tick = 0.05s)
        public int TickDelay;

        public bool IsPowered;

        // Bắt sườn lên (tắt -> bật) cho khối Repeating
        public bool WasActive;

        public bool PendingExecution;

        public bool PendingChainExecution;

        public int DelayCounter;

        // Chống vòng lặp vô hạn trong chuỗi Chain ở cùng 1 tick (SubsystemCommandBlockBehavior.PerformCommand)
        public long LastExecutionTick = -1L;

        // Khử spam log trùng lặp lên Console cho khối Repeating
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
