// Chuyển thể từ Mojang Brigadier 1.3.11 (Giấy phép MIT - Copyright (c) Microsoft Corporation).

namespace ZanJhat.Core
{
    public interface IMessage
    {
        string GetString();
    }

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
