# Kiến trúc Hệ thống Command — ZanJhat Core (Mojang Brigadier 1.3.11 C# Port)

Hệ thống Command của **ZanJhat Core** (namespace gốc duy nhất `ZanJhat.Core`) được chuyển thể trọn vẹn từ **Mojang Brigadier 1.3.11** (giấy phép MIT — Copyright (c) Microsoft Corporation), loại bỏ hoàn toàn cơ chế lệnh kiểu cũ để thống nhất **100% một kiến trúc duy nhất chuẩn Minecraft**, sẵn sàng cho **Command Block** (Impulse / Chain / Repeat) và các mod phụ thuộc.

### Các lỗi đã biết của Brigadier gốc được khắc phục sẵn trong bản port
- **#103**: `BrigadierStringReader.IsAllowedInUnquotedString` hỗ trợ ký tự Unicode (`char.IsLetterOrDigit`, gõ tiếng Việt không cần ngoặc kép) nhưng vẫn bảo vệ các ký tự phân cách cú pháp.
- **#110**: `CommandContext<TSource>` bổ sung `HasArgument(name)` và `GetArgumentOrDefault<T>(name, defaultValue)`.
- **#87**: Nếu một literal khớp nhưng không đủ quyền `Requirement`, bộ phân tích vẫn thử nhánh `Argument` dự phòng cùng cấp.
- **#48**: `DynamicNCommandExceptionType` truyền đầy đủ mảng tham số.
- **#46**: Alias `Redirect` tới lệnh không tham số vẫn thực thi bình thường.
- **#112 / #35**: Cung cấp lớp tiện ích `Commands.Literal(...)` và `Commands.Argument(...)` gắn sẵn `CommandSource` giúp viết lệnh gọn gàng.

---

## 1. Cấu trúc thư mục và thứ tự các tệp

### 1.1. Tầng tích hợp với Survivalcraft 2
1. `Managers/CommandManager.cs`: Khởi tạo `CommandDispatcher<CommandSource>`, tự động quét mọi lớp triển khai `ICommandRegistrar` trong `ZanJhatCore` và toàn bộ mod trong `ModsManager.Dlls`.
2. `Component/ComponentConsole.cs`: Component trên người chơi, gửi lệnh vào `SubsystemConsole` và mở `ConsoleDialog`.
3. `Subsystem/SubsystemConsole.cs`: Quản lý log (`m_logs`), lịch sử (`CommandHistory`), bí danh (`Aliases`), biến phiên (`EnvironmentVariables`), tách chuỗi lệnh (`;`/`&&`), nội suy `$var`, gọi `CommandManager.Dispatcher.Execute(...)`, phát hook `CommandExecuting`/`CommandExecuted`, và cung cấp `ExecuteCommandBlock(...)` / `ExecuteCommandFromSource(...)`.
4. `Dialog/ConsoleDialog.cs`: Hộp thoại Console hiển thị RichText đa màu và lấy gợi ý trực tiếp từ `CommandManager.Dispatcher.GetCompletionSuggestions(...)`.

### 1.2. Tầng lõi Mojang Brigadier 1.3.11 (`ZanJhatCore/Command/Engine/`)
1. `Message.cs`: `IMessage`, `LiteralMessage`.
2. `Delegates.cs`: `CommandDelegate<TSource>`, `RedirectModifier<TSource>`, `SingleRedirectModifier<TSource>`, `ResultConsumer<TSource>`, `AmbiguityConsumer<TSource>`.
3. `BrigadierStringReader.cs`: `IImmutableStringReader`, `BrigadierStringReader` (đặt tên tránh trùng `System.IO.StringReader`).
4. `CommandDispatcher.cs`: `CommandDispatcher<TSource>` (`Register`, `Parse`, `Execute`, `GetAllUsage`, `GetSmartUsage`, `GetCompletionSuggestions`, `GetPath`, `FindNode`, `FindAmbiguities`).
5. `Context/CommandContext.cs`: `StringRange`, `ParsedArgument`, `ParsedCommandNode`, `SuggestionContext`, `CommandContext`, `CommandContextBuilder`, `ParseResults`.
6. `Context/ContextChain.cs`: `ContextChainStage`, `ContextChain<TSource>` (mới từ Brigadier 1.3.x — trải phẳng chuỗi `Modifiers` và `Executable`).
7. `Tree/CommandNodes.cs`: `CommandNode`, `RootCommandNode`, `LiteralCommandNode`, `ArgumentCommandNode`.
8. `Builder/ArgumentBuilders.cs`: `ArgumentBuilder`, `LiteralArgumentBuilder`, `RequiredArgumentBuilder`.
9. `Arguments/BuiltInArgumentTypes.cs`: `IArgumentType<T>` (hỗ trợ cả `Parse(reader)` và `Parse(reader, source)` của 1.3.11), `BoolArgumentType`, `IntegerArgumentType`, `LongArgumentType`, `FloatArgumentType`, `DoubleArgumentType`, `StringArgumentType`, `EnumArgumentType<TEnum>`.
10. `Arguments/SurvivalcraftArgumentTypes.cs`: `RelativeCoord` (`~`), `EntitySelector` (`@s`, `@p`, `@a`, `@r`, `@e[type=,name=,distance=,r=,rm=,limit=,c=,sort=,x=,y=,z=]`), `BlockArgumentType`, `ColorArgumentType`.
11. `Exceptions/CommandExceptions.cs`: `ICommandExceptionType`, `IBuiltInExceptionProvider`, `BuiltInExceptions`, `Simple/Dynamic/Dynamic2/Dynamic3/Dynamic4/DynamicNCommandExceptionType`, `CommandSyntaxException`, `CommandException`.
12. `Suggestion/Suggestions.cs`: `Suggestion`, `IntegerSuggestion`, `Suggestions`, `SuggestionsBuilder`, `SuggestionProvider<TSource>`.
13. `Runtime/CommandSourceAndResult.cs`: `CommandSource`, `CommandSourceType`, `CommandExecutionResult`, `ICommandRegistrar`, `Commands`.
14. `Runtime/ConsoleInfrastructure.cs`: `IConsole`, `ConsoleColorMapper`, `ConsoleWriter`, `ConsoleExtensions`, `SurvivalcraftConsole`, `CommandBlockConsole`, `CommandTokenizer`.

### 1.3. Các nhóm lệnh tích hợp sẵn (`ZanJhatCore/Command/`)
- `BuiltInCommands/ExecuteCommand.cs`: `/execute as|at|positioned|rotated|if|unless|run ...`
- `BuiltInCommands/HelpCommand.cs`: `/help [command]` (alias `/?`)
- `BuiltInCommands/WorldCommands.cs`: `/setblock`, `/fill`, `/summon`, `/kill`, `/time`, `/gamemode` (tự lưu/đóng/tải lại thế giới, kèm nhánh `noreload`, alias `/gm`)
- `BuiltInCommands/PlayerCommands.cs`: `/tp` (alias `/teleport`), `/pos` (alias `/position`), `/heal`, `/effect`, `/dat` (alias `/damagetool`), `/dm` (alias `/devmode`)
- `BuiltInCommands/SystemCommands.cs`: `/clear` (alias `/cls`), `/echo`, `/alias`, `/env`, `/history`
- `InventoryCommand/InventoryCommands.cs`: `/inv give|clear|list|slot info` (aliases `/inventory`, `/give`)
- `ExportCommand/ExportCommands.cs`: `/export blocks|furniture`

---

## 2. Luồng hoạt động

1. **Khởi tạo**: `CommandManager.Initialize()` tạo `CommandDispatcher<CommandSource>` và tự động quét mọi lớp triển khai `ICommandRegistrar` trong `ZanJhatCore` cùng `ModsManager.Dlls`.
2. **Gợi ý trực tiếp**: Khi gõ `/` trong `ConsoleDialog`, hộp thoại gọi `CommandManager.Dispatcher.Parse(body, source)` rồi `GetCompletionSuggestions(parse, body.Length)` để dựng thanh nút gợi ý theo đúng ngữ cảnh con trỏ.
3. **Tiền xử lý tại `SubsystemConsole`**: Tách chuỗi lệnh nối tiếp (`;` / `&&`), mở rộng biến `$var` và `Aliases`, gọi hook `CommandExecuting`. Tạo `CommandBlockConsole` (nếu từ Command Block hoặc `Silent`) hoặc `SurvivalcraftConsole` (nếu từ người chơi).
4. **Thực thi trên `CommandDispatcher`**: Phân tích thành `ParseResults` -> trải phẳng qua `ContextChain.TryFlatten` -> chạy toàn bộ `Modifiers` (`Redirect`/`Fork`) -> chạy `Executable` và trả về `int` làm `SuccessCount`.
5. **Trả kết quả**: Đóng gói `CommandExecutionResult(Success, SuccessCount, ExitCode, LastOutput, ErrorOutput)`, gọi `source.NotifyResult(result)` và phát sự kiện `SubsystemConsole.CommandExecuted`.

---

## 3. Cách tạo lệnh cho Mod phụ thuộc

Triển khai `ICommandRegistrar` (sẽ được `CommandManager` tự động quét khi mod nạp trong `ModsManager.Dlls`):

```csharp
using ZanJhat.Core;

namespace MyMod
{
    public sealed class MyCommands : ICommandRegistrar
    {
        public void Register(CommandDispatcher<CommandSource> dispatcher)
        {
            var node = dispatcher.Register(
                Commands.Literal("healme", "Hồi máu nhanh cho mục tiêu.")
                    .Requires(src => src.HasPermission(2))
                    .Then(Commands.Argument("targets", EntitySelectorArgumentType.Entities())
                        .Executes(ctx =>
                        {
                            var players = EntitySelectorArgumentType.GetSelector(ctx, "targets").ResolvePlayers(ctx.Source);
                            foreach (var p in players) p.ComponentHealth?.Heal(1f);
                            ctx.Source.Console?.WriteSuccess($"Đã hồi máu cho {players.Count} người chơi.");
                            return players.Count; // Trả trực tiếp SuccessCount cho Command Block
                        })));

            Commands.RegisterAlias(dispatcher, "hm", node);
        }
    }
}
```

---

## 4. Event, Hook và API cho Command Block

- **`SubsystemConsole.MessageAdding`**: `delegate bool MessageAddingEventHandler(ComponentConsole sender, ref MessageLogEntry entry)` — sửa hoặc trả `false` để chặn log/lệnh.
- **`SubsystemConsole.MessageAdded`**: `event Action<MessageLogEntry>` — thông báo sau khi thêm log.
- **`SubsystemConsole.CommandExecuting`**: `event Func<ComponentConsole, string, string[], bool>` — trả `false` để hủy lệnh trước khi chạy.
- **`SubsystemConsole.CommandExecuted`**: `event Action<ComponentConsole, string, string[], bool>` — thông báo kết quả sau khi chạy.
- **`ComponentConsole.ConsoleOpened`**: `event Action<ComponentConsole>` — kích hoạt khi mở hộp thoại Console.
- **API Command Block**:
  ```csharp
  CommandExecutionResult result = subsystemConsole.ExecuteCommandBlock(
      blockPosition: new Vector3(x + 0.5f, y + 0.5f, z + 0.5f),
      commandText: commandString,
      blockName: "CommandBlock",
      silent: false,
      mirrorToConsole: false);
  ```
