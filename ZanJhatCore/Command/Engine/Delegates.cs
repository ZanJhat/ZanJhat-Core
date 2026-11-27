// Chuyển thể từ Mojang Brigadier 1.3.11 (Giấy phép MIT - Copyright (c) Microsoft Corporation).
using System.Collections.Generic;

namespace ZanJhat.Core
{
    /// <summary>
    /// Hàm thực thi lệnh trả về mã kết quả nguyên (<c>SuccessCount</c>, 0 = thất bại, &gt;= 1 = số mục tiêu thành công).
    /// Tương đương <c>com.mojang.brigadier.Command&lt;S&gt;</c>.
    /// </summary>
    public delegate int CommandDelegate<TSource>(CommandContext<TSource> context);

    /// <summary>
    /// Hàm biến đổi/nhân bản nguồn thực thi khi chuyển hướng hoặc phân nhánh (<c>Fork</c>).
    /// Tương đương <c>com.mojang.brigadier.RedirectModifier&lt;S&gt;</c>.
    /// </summary>
    public delegate IEnumerable<TSource> RedirectModifier<TSource>(CommandContext<TSource> context);

    /// <summary>
    /// Hàm biến đổi 1-1 nguồn thực thi khi chuyển hướng (<c>Redirect</c>).
    /// Tương đương <c>com.mojang.brigadier.SingleRedirectModifier&lt;S&gt;</c>.
    /// </summary>
    public delegate TSource SingleRedirectModifier<TSource>(CommandContext<TSource> context);

    /// <summary>
    /// Callback nhận kết quả sau mỗi lần thực thi lệnh trong chuỗi <see cref="ContextChain{TSource}" />.
    /// Tương đương <c>com.mojang.brigadier.ResultConsumer&lt;S&gt;</c>.
    /// </summary>
    public delegate void ResultConsumer<TSource>(CommandContext<TSource> context, bool success, int result);

    /// <summary>
    /// Callback báo cáo các nhánh nhập nhằng trong cây lệnh.
    /// Tương đương <c>com.mojang.brigadier.AmbiguityConsumer&lt;S&gt;</c>.
    /// </summary>
    public delegate void AmbiguityConsumer<TSource>(
        CommandNode<TSource> parent,
        CommandNode<TSource> child,
        CommandNode<TSource> sibling,
        IEnumerable<string> inputs);
}
