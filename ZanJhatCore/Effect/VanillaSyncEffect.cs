using Engine;
using Game;

namespace ZanJhat.Core
{
    // Lớp cơ sở cho Effect phản chiếu một trạng thái vanilla của SC2 (Sickness, Flu, OnFire, Stun).
    // Đồng bộ 2 chiều:
    //  - Vanilla -> Effect: Update() cập nhật EndTime mỗi frame trực tiếp (không tạo object, không MarkGuiDirty).
    //  - Effect -> Vanilla: OnEffectAdded/Merge ghi thời lượng vào component vanilla; Dispel/Remove xóa trạng thái vanilla.
    public abstract class VanillaSyncEffect : Effect
    {
        // Giá trị ghi vào component vanilla để biểu diễn "vô hạn" (vanilla chỉ trừ dần dt nên gần như không đổi)
        public const float VanillaInfiniteValue = float.MaxValue;

        private const float InfiniteThreshold = float.MaxValue * 0.5f;

        protected VanillaSyncEffect(ComponentEffect owner, double duration)
            : base(owner, duration)
        {
        }

        // Chuyển giá trị thô của vanilla thành duration truyền cho constructor của Effect
        public static double ToDuration(float vanillaValue) =>
            vanillaValue >= InfiniteThreshold ? InfiniteDuration : vanillaValue;

        protected abstract bool HasVanillaComponent { get; }

        // Giá trị thô còn lại của component vanilla; chỉ truy cập khi HasVanillaComponent = true
        protected abstract float VanillaRemaining { get; set; }

        protected virtual void ApplyToVanilla(float remaining)
        {
            if (remaining > VanillaRemaining)
                VanillaRemaining = remaining;
        }

        protected virtual void ClearVanilla()
        {
            VanillaRemaining = 0f;
        }

        public bool IsSupported => HasVanillaComponent;

        public bool IsVanillaActive => HasVanillaComponent && VanillaRemaining > 0f;

        private float GetRemainingForVanilla(double currentTime)
        {
            if (IsInfinite)
                return VanillaInfiniteValue;

            double remaining = MathUtils.Max(0.0, EndTime - currentTime);
            return remaining >= InfiniteThreshold ? VanillaInfiniteValue : (float)remaining;
        }

        private void PushToVanilla(double currentTime)
        {
            if (!HasVanillaComponent)
                return;

            float remaining = GetRemainingForVanilla(currentTime);
            if (remaining > 0f)
                ApplyToVanilla(remaining);
        }

        public override void Update(float dt)
        {
            double now = SubsystemGameInfo.TotalElapsedGameTime;

            // Trạng thái vanilla đã hết (tự hết, bị /effect clear, chế độ Creative...) -> cho Effect hết hạn ngay
            if (!IsVanillaActive)
            {
                IsInfinite = false;
                EndTime = now;
                return;
            }

            float raw = VanillaRemaining;

            if (raw >= InfiniteThreshold)
            {
                if (!IsInfinite)
                {
                    IsInfinite = true;
                    StartTime = now;
                }
                EndTime = double.PositiveInfinity;
                return;
            }

            if (IsInfinite)
            {
                // Vanilla bị gán lại bởi nơi khác (vd StartSickness đặt 900) -> chuyển về hữu hạn
                IsInfinite = false;
                StartTime = now;
                EndTime = now + raw;
                return;
            }

            double newEnd = now + raw;
            if (newEnd > EndTime + 0.5)
                StartTime = now; // vanilla vừa được gia hạn/kích hoạt lại -> bắt đầu lại thanh tiến trình

            EndTime = newEnd;
        }

        public override void OnEffectAdded(double currentTime)
        {
            PushToVanilla(currentTime);
        }

        public override void Merge(Effect effect, double currentTime)
        {
            if (effect == null)
                return;

            base.Merge(effect, currentTime);
            PushToVanilla(currentTime);
        }

        public override bool OnEffectDispelled(double currentTime)
        {
            if (IsVanillaActive)
                ClearVanilla();

            return true;
        }

        // RemoveEffect()/ClearEffects() không đi qua Dispel; xóa luôn trạng thái vanilla để UpdateBaseEffect() không thêm lại.
        // Khi hết hạn tự nhiên vanilla đã bằng 0 nên đây là no-op.
        public override void OnEffectRemoved()
        {
            if (IsVanillaActive)
                ClearVanilla();
        }
    }
}
