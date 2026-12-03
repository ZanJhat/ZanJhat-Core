# Hệ thống Effect (ZanJhat Core)

Hệ thống Effect của **ZanJhat Core** được thiết kế tách lớp rõ ràng giữa logic thực thể chung (`ComponentEffect`) và giao diện người chơi (`ComponentPlayerEffect`), tham chiếu mô hình `MobEffect` / `MobEffectInstance` của Minecraft để tối ưu hiệu năng và mở rộng dễ dàng cho các mod phụ thuộc.

## 1. Kiến trúc phân lớp

- **`ComponentEffect`** (`ZanJhatCore/Component/ComponentEffect.cs`):
  - Gắn lên mọi `Creature` (sinh vật, mob) qua `ZC-Creature.xdb`.
  - Quản lý danh sách hiệu ứng, tra cứu O(1) theo `Id`, nhịp tick định kỳ (`TickInterval` / `OnEffectTick`), hiệu ứng tức thời (`IsInstantaneous`), thời lượng vô hạn (`Effect.InfiniteDuration`), lưu/tải dữ liệu (`EffectsData`), và vẽ 3D bằng `SharedOutlineShader` dùng chung toàn cục.
  - Không chứa bất kỳ trường UI/HUD nào (giảm bộ nhớ và chi phí Update cho hàng trăm sinh vật).
- **`ComponentPlayerEffect : ComponentEffect`** (`ZanJhatCore/Component/ComponentPlayerEffect.cs`):
  - Gắn lên `Player` (giữ nguyên tên thành phần `Effect` trong `ZC-Creature.xdb` nên tương thích 100% với bản lưu thế giới cũ và lệnh `Entity.FindComponent<ComponentEffect>()`).
  - Quản lý HUD hiệu ứng (`AutoSizeCanvasWidget`, `EffectsPanel`), tỷ lệ `Scale`, hướng `LayoutDirection`, màu viền theo `AccentColor`, cập nhật tiến trình (`UpdateProgress`), mở hộp thoại `EffectsWidget` và phát hook `EffectUiBuilt`.
- **`EffectManager`** (`ZanJhatCore/Managers/EffectManager.cs`):
  - Tự động quét mọi lớp triển khai `IEffectRegistrar` trong `ModsManager.Dlls` khi khởi động (tương tự `ICommandRegistrar` của `CommandManager`).
  - Hỗ trợ truyền cấp độ/stack (`levelOrStack`) khi tạo hiệu ứng và gom nhóm `RegisteredDrawOrders` tĩnh để `SubsystemDrawing` luôn đăng ký đúng `DrawOrders` ngay từ lúc thực thể được sinh ra.

## 2. Cách mod phụ thuộc tạo và đăng ký Effect tùy chỉnh

```csharp
using ZanJhat.Core;

public class PoisonEffect : LevelEffect
{
    public override string Id => "mymod:poison";
    public override string Name => "Poison";
    public override string IconPath => "Textures/Effects/Poison";
    public override EffectType EffectType => EffectType.Debuff;
    public override bool NeedSave => true;
    public override double TickInterval => 1.0;

    public PoisonEffect(ComponentEffect owner, double duration, int level = 1)
        : base(owner, duration, level, maximumLevel: 5) { }

    public override void OnEffectTick(double currentTime)
    {
        ComponentHealth?.Injure(0.05f * CurrentLevel, null, false, "Poison");
    }
}

public class MyModEffectRegistrar : IEffectRegistrar
{
    public void Register()
    {
        EffectManager.Register("mymod:poison", (owner, duration, level) => new PoisonEffect(owner, duration, level));
    }
}
```

## 3. API chính cho mod phụ thuộc

- Tra cứu: `HasEffect(id)`, `HasEffect<T>()`, `GetEffect(id)`, `GetEffect<T>()`
- Áp dụng: `AddEffect(effect)` hoặc `AddEffect(id, duration, levelOrStack, source)` (truyền `Effect.InfiniteDuration` = `-1` cho hiệu ứng vô hạn)
- Gỡ bỏ / hóa giải: `RemoveEffect(id)`, `DispelEffect(effect)`, `DispelAll(EffectType.Debuff)`, `ClearEffects()`
- Hook sự kiện:
  - Trên `ComponentEffect`: `EffectAdding`, `EffectAdded`, `EffectMerged`, `EffectRemoved`, `EffectExpired`, `EffectDispelled`
  - Trên `ComponentPlayerEffect`: `EffectUiBuilt`
