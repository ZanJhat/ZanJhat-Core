// Chuyển thể từ Mojang Brigadier 1.3.11 (Giấy phép MIT - Copyright (c) Microsoft Corporation).

namespace ZanJhat.Core
{
    /// <summary>
    /// Đại diện cho một thông điệp hiển thị trong hệ thống lệnh (lỗi cú pháp, chú giải gợi ý).
    /// Tương đương <c>com.mojang.brigadier.Message</c>.
    /// </summary>
    public interface IMessage
    {
        string GetString();
    }

    /// <summary>
    /// Thông điệp chuỗi văn bản thuần. Tương đương <c>com.mojang.brigadier.LiteralMessage</c>.
    /// </summary>
    public sealed class LiteralMessage : IMessage
    {
        private readonly string m_string;

        public LiteralMessage(string value)
        {
            m_string = value ?? string.Empty;
        }

        public string GetString() => m_string;

        public override string ToString() => m_string;
    }
}
