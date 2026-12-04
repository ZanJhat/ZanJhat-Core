// Chuyển thể từ Mojang Brigadier 1.3.11 (Giấy phép MIT - Copyright (c) Microsoft Corporation).
using System.Collections.Generic;

namespace ZanJhat.Core
{
    // Giá trị trả về là SuccessCount (0 = thất bại, >= 1 = thành công), được Command Block Conditional đọc trực tiếp.
    public delegate int CommandDelegate<TSource>(CommandContext<TSource> context);

    public delegate IEnumerable<TSource> RedirectModifier<TSource>(CommandContext<TSource> context);

    public delegate TSource SingleRedirectModifier<TSource>(CommandContext<TSource> context);

    public delegate void ResultConsumer<TSource>(CommandContext<TSource> context, bool success, int result);

    public delegate void AmbiguityConsumer<TSource>(
        CommandNode<TSource> parent,
        CommandNode<TSource> child,
        CommandNode<TSource> sibling,
        IEnumerable<string> inputs);
}
