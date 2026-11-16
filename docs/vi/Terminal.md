# Tài Liệu Kỹ Thuật & Hướng Dẫn Phát Triển Hệ Thống Terminal (ZanJhat Core)

Tài liệu này mô tả toàn diện kiến trúc, luồng xử lý nội bộ, cú pháp dòng lệnh và hướng dẫn tích hợp API của hệ thống **ZanJhat Core Terminal** (lấy cảm hứng từ **CliFx**, được thiết kế chuyên biệt và tối ưu hóa 100% cho môi trường runtime của **Survivalcraft 2 API v1.9.5.1** trên cả Android và PC).

---

## Mục Lục

1. [Tổng Quan & Triết Lý Thiết Kế](#1-tổng-quan--triết-lý-thiết-kế)
2. [Cấu Trúc Thư Mục & Các Thành Phần Cốt Lõi](#2-cấu-trúc-thư-mục--các-thành-phần-cốt-lõi)
3. [Luồng Hoạt Động Nội Bộ (Execution Pipeline)](#3-luồng-hoạt-động-nội-bộ-execution-pipeline)
4. [Hướng Dẫn Cú Pháp Cho Người Dùng Trong Game](#4-hướng-dẫn-cú-pháp-cho-người-dùng-trong-game)
5. [Hướng Dẫn Dành Cho Modder: Tạo Lệnh Mới Với Attribute](#5-hướng-dẫn-dành-cho-modder-tạo-lệnh-mới-với-attribute)
6. [Bảng Các Kiểu Dữ Liệu Hỗ Trợ Tự Động Ép Kiểu (Type Binding)](#6-bảng-các-kiểu-dữ-liệu-hỗ-trợ-tự-động-ép-kiểu-type-binding)
7. [Xuất Log, Màu Sắc & RichText Qua `IConsole`](#7-xuất-log-màu-sắc--richtext-qua-iconsole)
8. [Kiểm Tra Hợp Lệ Dữ Liệu Đầu Vào (Validators)](#8-kiểm-tra-hợp-lệ-dữ-liệu-đầu-vào-validators)
9. [Tự Định Nghĩa Bộ Ép Kiểu Riêng (Custom Input Converter)](#9-tự-định-nghĩa-bộ-ép-kiểu-riêng-custom-input-converter)
10. [Đăng Ký Lệnh & Tích Hợp Từ Mod Phụ Thuộc (External Mods)](#10-đăng-ký-lệnh--tích-hợp-từ-mod-phụ-thuộc-external-mods)
11. [Hệ Thống Sự Kiện (Event Hooks) & Mở Rộng Nhân Terminal](#11-hệ-thống-sự-kiện-event-hooks--mở-rộng-nhân-terminal)
12. [Giao Diện `ConsoleDialog` & Hệ Thống Gợi Ý Lệnh (Autocomplete)](#12-giao-diện-consoledialog--hệ-thống-gợi-ý-lệnh-autocomplete)
13. [Tương Thích Ngược Với Lớp `Command` Cũ](#13-tương-thích-ngược-với-lớp-command-cũ)
14. [Danh Sách Toàn Bộ Lệnh Dựng Sẵn Trong ZanJhat Core](#14-danh-sách-toàn-bộ-lệnh-dựng-sẵn-trong-zanjhat-core)

---

## 1. Tổng Quan & Triết Lý Thiết Kế

Hệ thống Command ban đầu chỉ tách chuỗi đơn giản bằng dấu cách (`Split(' ')`) và ép kiểu thủ công theo chỉ số mảng `object[] args`. Khi xây dựng các lệnh phức tạp (như lệnh có nhiều cờ tùy chọn, chuỗi chứa khoảng trắng, tọa độ tương đối `~`, lệnh con nhiều cấp, tự động sinh hướng dẫn `--help`, gợi ý lệnh khi đang gõ), cách tiếp cận cũ trở nên rất khó bảo trì.

Hệ thống **ZanJhat Core Terminal** giải quyết triệt để vấn đề này bằng kiến trúc **Declarative Attribute-based CLI** lấy cảm hứng từ thư viện **CliFx**:

- **Khai báo bằng Attribute trực quan**: Mỗi lệnh là một lớp C# độc lập gắn `[Command]`, mỗi tham số vị trí là một thuộc tính (Property) gắn `[CommandParameter]`, và mỗi cờ/tùy chọn là một thuộc tính gắn `[CommandOption]`.
- **Tự động ép kiểu (Auto Type Activation)**: Không cần viết hàm `int.TryParse` hay `Enum.TryParse`. Engine tự động chuyển chuỗi đầu vào sang kiểu dữ liệu của Property (`int`, `float`, `bool`, `Enum`, `Vector3`, `Color`, `RelativeCoord`, `PlayerTarget`, mảng `T[]`, `List<T>`...).
- **Tự động sinh Help (`-h` / `--help`)**: Dựa trên metadata của Attribute, giá trị mặc định của Property và danh sách giá trị hợp lệ (như các phần tử của `Enum`), Terminal tự động vẽ bảng hướng dẫn đa màu sắc chuẩn CLI mà lập trình viên không cần tự viết chuỗi `Usage` thủ công.
- **Không phụ thuộc thư viện ngoài (Zero External Dependencies)**: Toàn bộ bộ phân tích cú pháp, ánh xạ kiểu và hiển thị được viết thuần bằng .NET/C# kết hợp trực tiếp với `Engine.dll` và `Survivalcraft.dll`, đảm bảo biên dịch và chạy mượt 100% trên cả **Android** lẫn **PC (Windows/Linux)**.

---

## 2. Cấu Trúc Thư Mục & Các Thành Phần Cốt Lõi

Toàn bộ mã nguồn của hệ thống Terminal nằm trong namespace `ZanJhat.Core` (chỉ cần `using ZanJhat.Core;` là sử dụng được mọi thành phần) và được phân chia rõ ràng theo chức năng:

```text
ZanJhat-Core-main/
├── Content/
│   ├── Assets/Dialogs/ConsoleDialog.xml       # Giao diện XML của cửa sổ Terminal trong game
│   ├── ZC-Subsystem.xdb                       # Khai báo SubsystemConsole vào Project
│   └── ZC-Creature.xdb                        # Gắn ComponentConsole vào thực thể Player
├── docs/
│   └── vi/
│       └── Terminal.md                        # Tài liệu kỹ thuật tiếng Việt (file này)
└── ZanJhatCore/
    ├── Command/                               # Chứa các lệnh thực thi trong game
    │   ├── Command.cs                         # Lớp Command cũ (giữ lại để tương thích ngược) + Adapter
    │   ├── TeleportCommand.cs                 # Lệnh /tp
    │   ├── PositionCommand.cs                 # Lệnh /position (/pos, /where)
    │   ├── DevModeCommand.cs                  # Lệnh /dm (/devmode)
    │   ├── DamageActiveToolCommand.cs         # Lệnh /dat (/damagetool)
    │   ├── InventoryCommand/                  # Nhóm lệnh /inv (slot info, give, clear, list)
    │   ├── ExportCommand/                     # Nhóm lệnh /export (blocks, furniture)
    │   └── TerminalCommands/                  # Nhóm lệnh hệ thống & thế giới (help, clear, history, alias, env, echo, time, gamemode, effect, heal)
    ├── Component/
    │   └── ComponentConsole.cs                # Component gắn trên mỗi Player, tạo nút mở Terminal trên HUD
    ├── Dialog/
    │   └── ConsoleDialog.cs                   # Cửa sổ UI Terminal (hiển thị log RichText, thanh Autocomplete, lịch sử lệnh)
    ├── Managers/
    │   └── CommandManager.cs                  # Trung tâm đăng ký và tự động quét lệnh từ mọi Mod DLL
    ├── Subsystem/
    │   └── SubsystemConsole.cs                # Quản lý phiên Terminal của thế giới (Logs, History, Aliases, EnvVars, Events)
    └── Terminal/                              # LÕI ENGINE TERMINAL (Kiến trúc CliFx cho SC2)
        ├── ICommand.cs                        # Interface ICommand và lớp cơ sở tiện lợi SyncCommand
        ├── ICommandWithHelpOption.cs          # Interface tùy chọn kiểm tra trạng thái --help
        ├── ICommandWithVersionOption.cs       # Interface tùy chọn kiểm tra trạng thái --version
        ├── TerminalApplication.cs             # Bộ điều phối thực thi lệnh trung tâm
        ├── TerminalApplicationBuilder.cs      # Fluent Builder khởi tạo TerminalApplication
        ├── TerminalApplicationConfiguration.cs# Cấu hình danh sách lệnh và biến môi trường
        ├── TerminalApplicationMetadata.cs     # Thông tin tiêu đề, phiên bản của Terminal
        ├── Activation/                        # Bộ chuyển đổi kiểu dữ liệu & kiểm tra hợp lệ (Binders, Converters, Validators)
        ├── Autocomplete/                      # Bộ gợi ý lệnh thông minh theo ngữ cảnh (CommandAutoCompleter)
        ├── Binding/                           # Các Attribute ([Command], [CommandParameter], [CommandOption]) và Descriptor
        ├── Exceptions/                        # CliFxException và CommandException
        ├── Help/                              # Trình sinh hướng dẫn tự động (HelpWriter) và báo lỗi (ExceptionWriter)
        ├── Infrastructure/                    # IConsole, SurvivalcraftConsole, ConsoleWriter, ConsoleColorMapper
        └── Parsing/                           # Bộ tách từ (CommandLineTokenizer) và phân tích cú pháp (ParsedCommandLine)
```

---

## 3. Luồng Hoạt Động Nội Bộ (Execution Pipeline)

Khi người chơi nhập một dòng lệnh (bắt đầu bằng dấu `/`) trong `ConsoleDialog` hoặc khi một mod gọi `SubsystemConsole.ExecuteCommand(executor, commandText)`, hệ thống chạy qua **7 bước tuần tự**:

1. **Khởi tạo biến môi trường động (`SubsystemConsole.BuildEffectiveVariables`)**:
   Kết hợp các biến do người dùng đặt qua `/env set` với các biến thời gian thực của người chơi và thế giới (`$x`, `$y`, `$z`, `$pos`, `$player`, `$seed`, `$time`, `$gamemode`).
2. **Tách chuỗi đa lệnh (`CommandLineTokenizer.SplitChainedCommands`)**:
   Tách dòng lệnh theo dấu `;` hoặc `&&` (nếu nằm ngoài dấu ngoặc kép `"..."` / `'...'`), cho phép gộp nhiều lệnh trên cùng một dòng (ví dụ: `/time set day; /heal; /echo "Đã hồi phục!"`).
3. **Phân tách Token & Nội suy biến (`CommandLineTokenizer.Tokenize`)**:
   Tách từng đối số, xử lý chuỗi trong ngoặc kép `"..."`, ký tự escape `\"`, `\n`, `\t`, và thay thế mọi biến `$var` hoặc `${var}` bằng giá trị thực tế.
4. **Mở rộng Alias (`SubsystemConsole.Aliases`)**:
   Kiểm tra xem từ khóa đầu tiên có khớp với một bí danh do người dùng đặt qua `/alias set` hay không. Nếu có, thay thế bằng chuỗi lệnh gốc của alias đó.
5. **Định tuyến lệnh dài nhất & Phân tích cú pháp (`ParsedCommandLine.Parse`)**:
   - Tìm `CommandDescriptor` trong `CommandRootDescriptor` có tên (hoặc `Aliases`) khớp dài nhất với chuỗi token đầu vào (hỗ trợ hoàn hảo các lệnh phân cấp nhiều từ như `inv slot info`, `export blocks`, `effect add`).
   - Phân loại các token còn lại thành:
     - **Positional Arguments** (`ParsedPositionalArgument`): Các tham số truyền theo thứ tự vị trí.
     - **Options** (`ParsedOption`): Các cờ truyền theo tên `--option value`, `--option=value`, `-o value`, `-o=value`, hoặc cờ ngắn gộp `-abc`. Bộ phân tích tự động nhận biết số âm (như `-15.5`) và tọa độ tương đối (`~-10`) để không nhầm lẫn với cờ `-`.
6. **Khởi tạo Instance & Kích hoạt dữ liệu (`CommandActivator.Activate`)**:
   - Tạo một instance mới của lớp lệnh thông qua `DefaultTypeInstantiator`.
   - Nếu phát hiện cờ `-h` hoặc `--help`, dừng kích hoạt và gọi `HelpWriter` để in bảng hướng dẫn chi tiết của lệnh đó.
   - Chuyển đổi từng giá trị chuỗi sang kiểu dữ liệu thật của Property bằng `IInputConverter`, chạy toàn bộ `IInputValidator` gắn trên Property, và gán giá trị vào instance của lệnh.
7. **Thực thi lệnh (`ICommand.ExecuteAsync`) & Xuất kết quả (`SurvivalcraftConsole`)**:
   - Gọi hàm `ExecuteAsync(console)` (hoặc `Execute(console)` của `SyncCommand`).
   - Mọi văn bản ghi ra `console.Output` hoặc `console.Error` (kèm màu sắc `ConsoleColor`) được `ConsoleWriter` chuyển thành thẻ `<color=R,G,B,A>...</color>` và đẩy vào `SubsystemConsole.m_logs` để hiển thị trực tiếp trên `ConsoleDialog`.
   - Nếu lệnh ném ra `CommandException` hoặc lỗi ép kiểu `CliFxException`, `ExceptionWriter` sẽ in thông báo lỗi màu đỏ gọn gàng kèm bảng hướng dẫn (nếu `showHelp = true`).

---

## 4. Hướng Dẫn Cú Pháp Cho Người Dùng Trong Game

### 4.1. Cú pháp cơ bản, tham số và tùy chọn
```text
/tp 120 70 -45
/tp ~ ~10 ~ --yaw 90 --pitch 0
/tp ~ ~5 ~ -y=180 -p=-15 -t @a
```
- **Tham số vị trí (Parameters)**: Truyền trực tiếp theo thứ tự định nghĩa của lệnh (như `x`, `y`, `z`).
- **Tùy chọn dài (Long Options)**: Dùng `--tên giá_trị` hoặc `--tên=giá_trị` (ví dụ: `--yaw 90` hoặc `--yaw=90`).
- **Tùy chọn ngắn (Short Options)**: Dùng `-k giá_trị` hoặc `-k=giá_trị` (ví dụ: `-y 90` hoặc `-c`). Nhiều cờ boolean ngắn có thể viết gộp (ví dụ: `-rv`).
- **Xem hướng dẫn của bất kỳ lệnh nào**: Thêm `--help` hoặc `-h` vào cuối lệnh, hoặc gõ `/help <tên_lệnh>`:
  ```text
  /tp --help
  /inv slot info -h
  /help effect add
  ```

### 4.2. Chuỗi có khoảng trắng (Quotes)
Khi tên vật phẩm, tên hiệu ứng, tên người chơi hoặc nội dung tin nhắn có dấu cách, hãy bọc trong dấu ngoặc kép `"..."` hoặc ngoặc đơn `'...'`:
```text
/effect add "On Fire" 10
/echo "Xin chào thế giới Survivalcraft 2!" --color cyan
```

### 4.3. Tọa độ tương đối (`~`) và Bộ chọn mục tiêu (`@`)
- **Tọa độ tương đối (`~`)**:
  - `~`: Giữ nguyên tọa độ hiện tại của người chơi.
  - `~10`: Cộng thêm 10 đơn vị vào tọa độ hiện tại.
  - `~-5.5`: Trừ đi 5.5 đơn vị từ tọa độ hiện tại.
- **Bộ chọn mục tiêu (`PlayerTarget`)**:
  - `@s`: Chính người chơi đang thực thi lệnh (mặc định).
  - `@a`: Tất cả người chơi trong thế giới.
  - `@p`: Người chơi gần nhất.
  - `@r`: Một người chơi ngẫu nhiên.
  - `<Tên_Người_Chơi>`: Tìm theo tên chính xác hoặc một phần tên người chơi.

### 4.4. Biến động (`$var`) và Ghép chuỗi nhiều lệnh (`;`, `&&`)
- Hệ thống cung cấp sẵn các biến động tự động cập nhật theo trạng thái thực tế:
  - `$x`, `$y`, `$z`: Tọa độ X, Y, Z hiện tại của người chơi.
  - `$pos`: Chuỗi `"$x $y $z"`.
  - `$player`: Tên người chơi đang gõ lệnh.
  - `$seed`: Seed của thế giới.
  - `$time`: Tổng thời gian đã trôi qua của thế giới.
  - `$gamemode`: Chế độ chơi hiện tại.
- Người chơi có thể tạo thêm biến riêng bằng `/env set <tên> <giá_trị>` và nối nhiều lệnh bằng `;` hoặc `&&`:
  ```text
  /env set base "100 68 250"
  /echo "Vị trí hiện tại của $player là $pos"; /tp $base
  ```

---

## 5. Hướng Dẫn Dành Cho Modder: Tạo Lệnh Mới Với Attribute

Để tạo một lệnh mới, bạn chỉ cần tạo một class kế thừa từ `SyncCommand` (hoặc cài đặt `ICommand` nếu cần bất đồng bộ `ValueTask`) và gắn các Attribute `[Command]`, `[CommandParameter]`, `[CommandOption]`.

### 5.1. Ví dụ 1: Lệnh đơn giản có cả Parameter, Option và Validation
```csharp
using Engine;
using Game;
using ZanJhat.Core;

namespace MyCustomMod
{
    [Command("jump", Description = "Phóng người chơi lên không trung với lực tùy chỉnh.", Aliases = new[] { "leap", "launch" }, Category = "Player")]
    public class JumpCommand : SyncCommand
    {
        // Tham số vị trí số 0 (không bắt buộc vì có gán giá trị mặc định = 12f)
        [CommandParameter(0, Name = "power", IsRequired = false, Description = "Vận tốc nhảy theo trục Y.")]
        [RangeValidator(1.0, 100.0)]
        public float Power { get; set; } = 12f;

        // Tùy chọn cờ boolean: --forward hoặc -f
        [CommandOption("forward", 'f', Description = "Phóng kèm theo hướng nhìn phía trước của camera.")]
        public bool LaunchForward { get; set; } = false;

        // Tùy chọn chọn mục tiêu: --target hoặc -t (mặc định là bản thân @s)
        [CommandOption("target", 't', Description = "Người chơi mục tiêu (@s, @a, @p, @r hoặc tên).")]
        public PlayerTarget Target { get; set; } = PlayerTarget.Self;

        public override void Execute(IConsole console)
        {
            var players = Target.Resolve(console);
            if (players.Count == 0)
            {
                // Ném CommandException để dừng lệnh và in thông báo lỗi màu đỏ
                throw new CommandException($"Không tìm thấy người chơi nào khớp với '{Target}'.");
            }

            foreach (ComponentPlayer player in players)
            {
                ComponentBody body = player.ComponentBody;
                if (body == null) continue;

                Vector3 velocity = new Vector3(0f, Power, 0f);
                if (LaunchForward && player.GameWidget?.ActiveCamera != null)
                {
                    Vector3 lookDir = player.GameWidget.ActiveCamera.ViewDirection;
                    velocity += new Vector3(lookDir.X, 0f, lookDir.Z) * (Power * 0.8f);
                }

                body.Velocity = velocity;
                console.WriteSuccess($"Đã phóng {player.PlayerData?.Name} với lực {Power}!");
            }
        }
    }
}
```
Khi có class trên, người chơi có thể gọi ngay:
- `/jump` -> Nhảy thẳng lên với lực mặc định `12`.
- `/jump 25 -f` -> Nhảy về phía trước với lực `25`.
- `/jump 20 --forward --target @a` -> Phóng tất cả người chơi.
- `/jump --help` -> Tự động hiển thị bảng hướng dẫn đầy đủ cho lệnh `/jump`!

### 5.2. Ví dụ 2: Tạo hệ thống Lệnh Cha – Lệnh Con (Hierarchical Subcommands)
Giống hệt `CliFx`, bạn không cần tự viết hàm `Register(child)` lồng nhau. Chỉ cần đặt tên lệnh cách nhau bởi dấu cách:
- Lệnh gốc kế thừa từ `ContainerCommandStub`: `[Command("arena", ..., Aliases = new[] { "ar" })]` (mọi `Aliases` của lệnh cha đều tự động được kế thừa xuống toàn bộ lệnh con và cháu, ví dụ `/ar start` tương đương `/arena start`).
- Các lệnh con: `[Command("arena start", ...)]`, `[Command("arena stop", ...)]`, `[Command("arena spawn boss", ...)]`

```csharp
using ZanJhat.Core;

namespace MyCustomMod
{
    // 1. Lệnh cha đóng vai trò nhóm lệnh (khi gõ /arena sẽ tự động liệt kê các lệnh con)
    [Command("arena", Description = "Quản lý đấu trường quái vật.", Category = "Arena")]
    public class ArenaCommand : ContainerCommandStub
    {
    }

    // 2. Lệnh con: /arena start <wave> [--hardcore|-x]
    [Command("arena start", Description = "Bắt đầu một đợt quái vật trong đấu trường.", Category = "Arena")]
    public class ArenaStartCommand : SyncCommand
    {
        [CommandParameter(0, Name = "wave", Description = "Số thứ tự đợt tấn công.")]
        [RangeValidator(1, 50)]
        public int Wave { get; set; } = 1;

        [CommandOption("hardcore", 'x', Description = "Bật chế độ độ khó cao.")]
        public bool Hardcore { get; set; }

        public override void Execute(IConsole console)
        {
            console.WriteSuccess($"Đã bắt đầu Đợt {Wave} (Hardcore: {Hardcore})!");
        }
    }
}
```

### 5.3. Quy tắc tự động xác định `IsRequired` (Tham số bắt buộc vs. Tùy chọn)
Bạn có thể chỉ định tường minh `IsRequired = true` hoặc `IsRequired = false` trên `[CommandParameter]` và `[CommandOption]`. Nếu bạn không truyền `IsRequired`, Engine sẽ tự động suy luận:
1. Với **`[CommandParameter]`**:
   - Nếu Property có từ khóa `required` của C#, hoặc không phải kiểu `Nullable<T>` và không được gán giá trị khởi tạo khác mặc định -> **Bắt buộc (`IsRequired = true`)**.
   - Nếu Property là kiểu `Nullable<T>` (ví dụ `int?`, `float?`) hoặc có gán giá trị mặc định (ví dụ `public int Count { get; set; } = 1;`) -> **Không bắt buộc (`IsRequired = false`)**, và giá trị mặc định đó sẽ tự động được in ra trong màn hình `--help` (`Default: <1>`).
2. Với **`[CommandOption]`**:
   - Mặc định là **Không bắt buộc (`IsRequired = false`)** trừ khi bạn gắn `IsRequired = true` hoặc từ khóa `required`.

---

## 6. Bảng Các Kiểu Dữ Liệu Hỗ Trợ Tự Động Ép Kiểu (Type Binding)

`DefaultInputConverters` và `SurvivalcraftInputConverters` hỗ trợ sẵn mọi kiểu dữ liệu dưới đây cho cả `[CommandParameter]` và `[CommandOption]`:

| Kiểu dữ liệu C# | Cú pháp nhập trên Terminal | Ghi chú |
| :--- | :--- | :--- |
| `string`, `char` | `hello`, `"Chuỗi có dấu cách"` | Tự động gỡ dấu ngoặc bao ngoài |
| `bool`, `bool?` | `true`, `false`, `1`, `0`, `on`, `off`, `yes`, `no`, `enable`, `disable` | Với `[CommandOption]`, có thể truyền cờ trống (ví dụ `--repair`) mà không cần gõ `true` |
| `byte`, `sbyte`, `short`, `ushort`, `int`, `uint`, `long`, `ulong` | `42`, `-10`, `0xFF` | `int` và `byte` hỗ trợ cả hệ thập lục phân `0x...` |
| `float`, `double`, `decimal` | `3.14`, `-0.5`, `100` | Luôn dùng dấu chấm `.` (`InvariantCulture`), không bị lỗi dấu phẩy theo ngôn ngữ máy |
| `Enum` bất kỳ (VD: `GameMode`) | `Creative`, `creative`, `0` | Không phân biệt hoa thường; tự động liệt kê `Choices` trong `--help` và thanh Autocomplete |
| `Nullable<T>` (VD: `float?`, `int?`) | Giống kiểu `T` hoặc bỏ trống | Nếu không truyền sẽ mang giá trị `null` |
| `T[]`, `List<T>`, `IReadOnlyList<T>` | Nhiều giá trị liên tiếp | Dùng cho tham số cuối cùng (variadic) hoặc option nhận nhiều giá trị |
| `RelativeCoord` | `120`, `~`, `~10`, `~-3.5` | Gọi `coord.Resolve(currentValue)` để tính ra tọa độ thực tế |
| `PlayerTarget` | `@s`, `@a`, `@p`, `@r`, `TênPlayer` | Gọi `target.Resolve(console)` để lấy `List<ComponentPlayer>` |
| `Vector2` | `10,20.5` | Ngăn cách bởi dấu phẩy `,` (không khoảng trắng, hoặc bọc trong `"..."`) |
| `Vector3` | `10,64,-30.5` | Ngăn cách bởi dấu phẩy `,` |
| `Point2` | `4,8` | Tọa độ ô nguyên 2D |
| `Point3` | `12,64,-5` | Tọa độ ô nguyên 3D |
| `Color` | `red`, `cyan`, `#FFAA00`, `255,128,0`, `255,128,0,255` | Hỗ trợ tên màu tiếng Anh, mã Hex `#RRGGBB`/`#RRGGBBAA` và bộ số `R,G,B[,A]` |
| `DateTime`, `TimeSpan`, `Guid` | Chuẩn ISO / .NET | Phục vụ các lệnh thống kê hoặc quản lý dữ liệu |

---

## 7. Xuất Log, Màu Sắc & RichText Qua `IConsole`

Trong phương thức `Execute(IConsole console)` hoặc `ExecuteAsync(IConsole console)`, đối tượng `console` cung cấp đầy đủ công cụ truy cập thế giới game lẫn xuất thông tin ra màn hình Terminal:

### 7.1. Truy cập nhanh ngữ cảnh Survivalcraft 2
- `console.Player`: Trả về `ComponentPlayer` của người chơi vừa gõ lệnh.
- `console.Executor`: Trả về `ComponentConsole` của người chơi.
- `console.SubsystemConsole`: Trả về `SubsystemConsole` của thế giới.
- `console.Project`: Trả về `Project` hiện tại để tìm bất kỳ Subsystem nào (`console.Project.FindSubsystem<SubsystemTerrain>(true)`).
- Trong lớp kế thừa `SyncCommand`, bạn có thêm 3 hàm kiểm tra nhanh (tự động báo lỗi nếu không hợp lệ):
  - `ComponentPlayer player = RequirePlayer(console);`
  - `ComponentBody body = RequireBody(console);`
  - `ComponentMiner miner = RequireMiner(console);`

### 7.2. Các hàm xuất thông báo tiện lợi
```csharp
// Xuất thông tin thường (màu xám sáng)
console.WriteInfo("Đang kiểm tra dữ liệu...");

// Xuất thông báo thành công (màu xanh lá sáng)
console.WriteSuccess("Đã hoàn tất thao tác!");

// Xuất cảnh báo (màu vàng)
console.WriteWarning("Cảnh báo: Túi đồ sắp đầy.");

// Xuất lỗi (màu đỏ)
console.WriteError("Không thể thực hiện thao tác này.");
```

### 7.3. Đổi màu từng đoạn trên cùng một dòng theo phong cách CliFx
```csharp
using (console.WithForegroundColor(ConsoleColor.Cyan))
{
    console.Write("[ZanJhat] ");
}
console.Write("Trạng thái: ");
using (console.WithForegroundColor(ConsoleColor.Green))
{
    console.WriteLine("HOẠT ĐỘNG");
}
```

### 7.4. Xuất RichText kết hợp Màu RGB và Icon Texture của Survivalcraft 2
`ConsoleDialog` tích hợp trực tiếp với `RichTextParser` của `ZanJhat Core`, cho phép bạn nhúng nhiều màu `<color=R,G,B,A>...</color>` và cả hình ảnh `<icon=Đường/Dẫn/Texture>` ngay trong một dòng log:
```csharp
console.WriteRichText(
    "Nhận được <color=255,215,0>Chìa Khóa Vàng</color> <icon=Textures/Gui/To> thành công!");

// Nếu gọi trực tiếp trên UI ngoài Terminal, có thể bật wordWrap và giới hạn maxWidth:
WidgetUtils.AddRichText(
    parent: myContainer,
    text: "Đoạn văn bản dài có <color=95,235,255>nhiều màu sắc</color> và tự động xuống dòng!",
    defaultColor: Color.White,
    fontScale: 0.85f,
    margin: new Vector2(2f, 1f),
    verticalAlignment: WidgetAlignment.Center,
    horizontalAlignment: WidgetAlignment.Near,
    wordWrap: true,
    maxWidth: 610f);
```

---

## 8. Kiểm Tra Hợp Lệ Dữ Liệu Đầu Vào (Validators)

Bạn có thể gắn trực tiếp các Attribute kiểm tra hợp lệ lên Property của lệnh:

1. **`[RangeValidator(min, max)]`**: Kiểm tra giá trị số nằm trong đoạn `[min, max]`:
   ```csharp
   [CommandParameter(0, Name = "count")]
   [RangeValidator(1, 64)]
   public int Count { get; set; } = 1;
   ```
2. **`[NotEmptyValidator]`**: Đảm bảo chuỗi không rỗng hoặc chỉ chứa khoảng trắng.
3. **`[RegexValidator(pattern, CustomMessage = "...")]`**: Kiểm tra chuỗi khớp với biểu thức chính quy.
4. **Tự viết Validator tùy chỉnh (`InputValidator<T>`)**:
   ```csharp
   public class EvenNumberValidator : InputValidator<int>
   {
       public override IEnumerable<InputValidationError> Validate(int value)
       {
           if (value % 2 != 0)
               yield return Error($"Giá trị {value} phải là một số chẵn.");
       }
   }

   // Sử dụng trên Property:
   [CommandParameter(0, Validators = new[] { typeof(EvenNumberValidator) })]
   public int Number { get; set; }
   ```

---

## 9. Tự Định Nghĩa Bộ Ép Kiểu Riêng (Custom Input Converter)

Nếu mod của bạn có một kiểu dữ liệu riêng (ví dụ: `WeaponData` hoặc `Block`), bạn có thể kế thừa `ScalarInputConverter<T>` (cho tham số đơn) hoặc `SequenceInputConverter<T>` (cho tham số mảng/danh sách):

```csharp
using System;
using Game;
using ZanJhat.Core;

public class BlockInputConverter : ScalarInputConverter<Block>
{
    public override Block Convert(string rawValue)
    {
        if (int.TryParse(rawValue, out int id) && id >= 0 && id < BlocksManager.Blocks.Length)
            return BlocksManager.Blocks[id];

        foreach (Block b in BlocksManager.Blocks)
        {
            if (b != null && string.Equals(b.GetType().Name, rawValue, StringComparison.OrdinalIgnoreCase))
                return b;
        }

        throw new FormatException($"Không tìm thấy Block nào khớp với '{rawValue}'.");
    }
}
```
Bạn có 2 cách để sử dụng `BlockInputConverter`:
- **Cách 1 (Dùng cục bộ cho 1 Property)**:
  ```csharp
  [CommandParameter(0, Converter = typeof(BlockInputConverter))]
  public Block TargetBlock { get; set; }
  ```
- **Cách 2 (Đăng ký toàn cục cho mọi lệnh trong game)**:
  ```csharp
  DefaultInputConverters.RegisterScalar(new BlockInputConverter());
  ```
  Sau khi đăng ký toàn cục, bất kỳ lệnh nào khai báo `public Block MyBlock { get; set; }` đều sẽ tự động dùng `BlockInputConverter`!

---

## 10. Đăng Ký Lệnh & Tích Hợp Từ Mod Phụ Thuộc (External Mods)

### 10.1. Cơ chế Tự Động Quét (Auto-Discovery)
Khi game tải xong (`CoreModLoader.OnLoadingFinished`), `CommandManager.Initialize()` tự động quét:
1. Toàn bộ Assembly của `ZanJhatCore.dll`.
2. Toàn bộ các Assembly của các mod khác đang hoạt động trong `ModsManager.Dlls.Values`.

Do đó, **nếu bạn viết một mod phụ thuộc vào `ZanJhat Core`**, bạn chỉ cần:
1. Tham chiếu `ZanJhatCore.dll` trong project C# của mod.
2. Tạo class kế thừa `SyncCommand` (hoặc `ICommand`) và gắn `[Command("tên_lệnh")]`.
3. Hệ thống sẽ **tự động phát hiện và đăng ký lệnh** mà bạn không cần viết thêm bất kỳ dòng code khởi tạo nào!

### 10.2. Đăng ký thủ công (nếu muốn kiểm soát chủ động)
Trong trường hợp mod của bạn tạo lệnh động hoặc muốn đăng ký/hủy đăng ký theo điều kiện runtime:
```csharp
// Đăng ký 1 class lệnh theo Generic
CommandManager.Register<MyCustomCommand>();

// Đăng ký toàn bộ lệnh trong 1 Assembly
CommandManager.RegisterAssembly(typeof(MyModLoader).Assembly);

// Gỡ bỏ 1 lệnh theo tên
CommandManager.Unregister("jump");
```

---

## 11. Hệ Thống Sự Kiện (Event Hooks) & Mở Rộng Nhân Terminal

`SubsystemConsole` và `ComponentConsole` cung cấp các sự kiện (Events) để các mod khác có thể lắng nghe, ghi log, chặn lệnh (phân quyền Admin/Multiplayer) hoặc biến đổi nội dung tin nhắn:

### 11.1. Chặn hoặc sửa tin nhắn/log trước khi hiển thị (`MessageAdding`)
```csharp
var subsystemConsole = project.FindSubsystem<SubsystemConsole>(true);
subsystemConsole.MessageAdding += (ComponentConsole sender, ref MessageLogEntry entry) =>
{
    // Ví dụ: Thêm tiền tố [VIP] cho người chơi
    if (entry.Type == MessageType.Chat)
    {
        entry.Sender = "[VIP] " + entry.Sender;
    }
    // Trả về true để cho phép hiển thị, trả về false để chặn hoàn toàn tin nhắn
    return true;
};
```

### 11.2. Kiểm tra quyền hoặc chặn lệnh trước khi chạy (`CommandExecuting`)
```csharp
subsystemConsole.CommandExecuting += (ComponentConsole executor, string cmdName, string[] rawArgs) =>
{
    if (cmdName == "gamemode" && !CoreSettingsManager.DevMode)
    {
        subsystemConsole.AddMessage(null, MessageType.Error, "System", "Bạn cần bật DevMode (/dm true) trước khi đổi GameMode!");
        return false; // Hủy thực thi lệnh
    }
    return true; // Cho phép chạy tiếp
};
```

### 11.3. Lắng nghe sau khi lệnh thực thi xong (`CommandExecuted`)
```csharp
subsystemConsole.CommandExecuted += (ComponentConsole executor, string cmdName, string[] rawArgs, bool success) =>
{
    Log.Information($"Player {executor?.m_componentPlayer?.PlayerData?.Name} ran /{cmdName} -> Success={success}");
};
```

---

## 12. Giao Diện `ConsoleDialog` & Hệ Thống Gợi Ý Lệnh (Autocomplete)

Giao diện `ConsoleDialog` (`Content/Assets/Dialogs/ConsoleDialog.xml` và `ZanJhatCore/Dialog/ConsoleDialog.cs`) đã được thiết kế tối ưu cho thao tác trên cả màn hình cảm ứng **Android** lẫn bàn phím **PC**:

- **Thanh Gợi Ý Ngữ Cảnh (`SuggestionStackPanel`)**:
  - Ngay khi người chơi gõ dấu `/`, `CommandAutoCompleter.GetSuggestions(...)` phân tích vị trí con trỏ hiện tại để gợi ý:
    1. Tên lệnh gốc và các bí danh (`Aliases`).
    2. Tên các lệnh con (`Subcommands`) khi đã gõ xong lệnh cha (ví dụ gõ `/inv ` sẽ gợi ý `slot`, `give`, `clear`, `list`).
    3. Các cờ tùy chọn `--option` / `-o` khi gõ dấu `-`.
    4. Các giá trị hợp lệ của tham số hiện tại: danh sách phần tử `Enum` (như `Creative`, `Survival`...), `true`/`false`, tọa độ `~`, bộ chọn `@s`, `@a`, `@p`, `@r`, và tên những người chơi đang có mặt trong thế giới.
  - Trên **Android/Cảm ứng**: Chạm trực tiếp vào các nút chip gợi ý trên thanh ngang để điền nhanh.
  - Trên **PC**: Nhấn phím `Tab` để tự động điền gợi ý đầu tiên.
- **Điều hướng lịch sử lệnh (Command History)**:
  - Trên **PC**: Nhấn phím mũi tên `UpArrow` / `DownArrow` khi đang đặt con trỏ ở ô nhập liệu.
  - Trên **Android**: Nhấn hai nút `▲` (`HistoryPrevButton`) và `▼` (`HistoryNextButton`) trên thanh tiêu đề của Terminal.
- **Nút Tiện Ích Nhanh**:
  - Nút `/`: Chèn nhanh ký tự `/` hoặc chuyển sang `/help ` và mở bàn phím.
  - Nút `CPY`: Sao chép toàn bộ nội dung log hiện tại vào Clipboard hệ thống (`ClipboardManager.ClipboardString`).
  - Nút `CLR`: Xóa sạch màn hình log.

---

## 13. Tương Thích Ngược Với Lớp `Command` Cũ

Để đảm bảo không làm hỏng bất kỳ đoạn mã cũ nào của bạn hoặc của các bản mod cũ:
- Lớp trừu tượng `Command`, `CmdArgument`, `CmdArgType` và `CommandParsers` trong `ZanJhatCore/Command/Command.cs` vẫn được giữ nguyên 100% chữ ký hàm.
- Khi gọi `CommandManager.Register(new OldCustomCommand())`, `CommandManager` sẽ tự động bọc lệnh cũ đó qua bộ chuyển đổi `LegacyCommandAdapter` để lệnh cũ vẫn xuất hiện trong `/help`, hỗ trợ `--help` và gợi ý tên lệnh trên thanh Autocomplete của Terminal mới.

---

## 14. Danh Sách Toàn Bộ Lệnh Dựng Sẵn Trong ZanJhat Core

| Lệnh | Aliases | Nhóm | Cú pháp & Chức năng chính |
| :--- | :--- | :--- | :--- |
| `/help` | `/?` | System | `/help [command] [--category|-c <nhóm>]` — Xem danh sách lệnh hoặc hướng dẫn chi tiết của 1 lệnh. |
| `/clear` | `/cls` | System | `/clear` — Xóa toàn bộ lịch sử hiển thị trên màn hình Terminal. |
| `/history` | — | System | `/history [--limit|-n <số_lượng>] [--clear|-c]` — Xem hoặc xóa lịch sử các câu lệnh đã chạy. |
| `/alias` | — | System | `/alias set <tên> <lệnh...>`, `/alias remove <tên>`, `/alias list` — Tạo phím tắt/macro cho cụm lệnh dài. |
| `/env` | — | System | `/env set <khóa> <giá_trị>`, `/env unset <khóa>`, `/env list` — Quản lý biến môi trường phiên (`$var`). |
| `/echo` | — | System | `/echo <văn_bản...> [--color|-c <màu>]` — In chuỗi văn bản có màu ra Terminal (hỗ trợ nội suy `$pos`, `$player`...). |
| `/tp` | `/teleport` | Player | `/tp <x> <y> <z> [yaw] [pitch] [--yaw|-y] [--pitch|-p] [--target|-t <mục_tiêu>]` — Dịch chuyển tức thời (hỗ trợ `~`). |
| `/position` | `/pos`, `/where` | Player | `/position [--copy|-c] [--target|-t <mục_tiêu>]` — Xem tọa độ thực, tọa độ ô Block, Chunk và copy vào Clipboard. |
| `/heal` | — | Player | `/heal [amount] [--vitals|-v <bool>] [--target|-t <mục_tiêu>]` — Hồi máu, thể lực, thức ăn và chữa bệnh cảm/ốm. |
| `/inv` | `/inventory` | Inventory | Nhóm lệnh quản lý túi đồ người chơi. |
| `/inv slot info` | — | Inventory | `/inv slot info [slot=a]` — Xem chi tiết Value, Block ID, Data, số lượng và tên Mod sở hữu vật phẩm tại ô `slot`. |
| `/inv give` | `/give` | Inventory | `/inv give <id_hoặc_tên_block> [count=1] [--data|-d <data>] [--slot|-s <ô>] [--target|-t <mục_tiêu>]` — Thêm vật phẩm vào túi đồ. |
| `/inv clear` | — | Inventory | `/inv clear [--slot|-s <ô>] [--target|-t <mục_tiêu>]` — Xóa toàn bộ vật phẩm hoặc xóa 1 ô chỉ định trong túi đồ. |
| `/inv list` | — | Inventory | `/inv list` — Liệt kê toàn bộ các ô đang chứa vật phẩm trong túi đồ. |
| `/dat` | `/damagetool` | Inventory | `/dat [count=1] [--repair|-r]` — Gây hao mòn độ bền hoặc sửa chữa tối đa (`-r`) công cụ đang cầm trên tay. |
| `/time` | — | World | `/time`, `/time set <dawn\|day\|dusk\|night\|0.0..1.0>`, `/time add <giây>` — Xem hoặc chỉnh thời gian trong thế giới. |
| `/gamemode` | `/gm` | World | `/gamemode <Creative\|Survival\|Challenging\|Harmless\|Cruel\|Adventure>` — Đổi chế độ chơi của thế giới. |
| `/effect` | — | Effect | `/effect add <tên_effect> [thời_gian] [-t <mục_tiêu>]`, `/effect clear [-t <mục_tiêu>]`, `/effect list` — Quản lý hiệu ứng trạng thái của `EffectManager`. |
| `/export` | — | Tools | `/export blocks [skipInvalid] [includeMods] [-f <tên_file>]`, `/export furniture [-n <tiền_tố>]` — Xuất dữ liệu Block hoặc gói nội thất `.scfpack`. |
| `/dm` | `/devmode` | Dev | `/dm [enable]` — Bật, tắt hoặc đảo trạng thái chế độ nhà phát triển (`CoreSettingsManager.DevMode`). |
