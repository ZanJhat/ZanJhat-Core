using System;
using System.Collections.Generic;
using System.Text;

namespace ZanJhat.Core
{
    /// <summary>
    /// Tokenizes raw terminal input strings into CLI arguments, supporting:
    /// - Double quotes ("...") and single quotes ('...')
    /// - Escape sequences (\", \\, \n, \t)
    /// - Command chaining (';' and '&&' outside quotes)
    /// - Environment/session variable interpolation ($var or ${var})
    /// </summary>
    public static class CommandLineTokenizer
    {
        /// <summary>
        /// Splits a raw command line into one or more chained command segments separated by ';' or '&&' outside quotes.
        /// </summary>
        public static List<string> SplitChainedCommands(string rawInput)
        {
            var segments = new List<string>();
            if (string.IsNullOrWhiteSpace(rawInput))
                return segments;

            var current = new StringBuilder();
            char quoteChar = '\0';
            bool escaping = false;

            for (int i = 0; i < rawInput.Length; i++)
            {
                char c = rawInput[i];

                if (escaping)
                {
                    current.Append(c);
                    escaping = false;
                    continue;
                }

                if (c == '\\')
                {
                    current.Append(c);
                    escaping = true;
                    continue;
                }

                if (quoteChar != '\0')
                {
                    if (c == quoteChar)
                        quoteChar = '\0';
                    current.Append(c);
                    continue;
                }

                if (c == '"' || c == '\'')
                {
                    quoteChar = c;
                    current.Append(c);
                    continue;
                }

                if (c == ';')
                {
                    string seg = current.ToString().Trim();
                    if (!string.IsNullOrEmpty(seg))
                        segments.Add(seg);
                    current.Clear();
                    continue;
                }

                if (c == '&' && i + 1 < rawInput.Length && rawInput[i + 1] == '&')
                {
                    string seg = current.ToString().Trim();
                    if (!string.IsNullOrEmpty(seg))
                        segments.Add(seg);
                    current.Clear();
                    i++; // Skip second '&'
                    continue;
                }

                current.Append(c);
            }

            string tail = current.ToString().Trim();
            if (!string.IsNullOrEmpty(tail))
                segments.Add(tail);

            return segments;
        }

        /// <summary>
        /// Tokenizes a single command line string into individual argument strings.
        /// </summary>
        public static List<string> Tokenize(
            string commandLine,
            IReadOnlyDictionary<string, string> variables = null)
        {
            var tokens = new List<string>();
            if (string.IsNullOrWhiteSpace(commandLine))
                return tokens;

            string text = commandLine.Trim();
            if (text.StartsWith("/"))
                text = text.Substring(1).TrimStart();

            var current = new StringBuilder();
            char quoteChar = '\0';
            bool inToken = false;

            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];

                if (c == '\\' && i + 1 < text.Length)
                {
                    char next = text[i + 1];
                    if (next == '"' || next == '\'' || next == '\\' || next == '$')
                    {
                        current.Append(next);
                        inToken = true;
                        i++;
                        continue;
                    }
                    if (next == 'n')
                    {
                        current.Append('\n');
                        inToken = true;
                        i++;
                        continue;
                    }
                    if (next == 't')
                    {
                        current.Append('\t');
                        inToken = true;
                        i++;
                        continue;
                    }
                }

                if (quoteChar != '\0')
                {
                    if (c == quoteChar)
                    {
                        quoteChar = '\0';
                    }
                    else
                    {
                        current.Append(c);
                    }
                    continue;
                }

                if (c == '"' || c == '\'')
                {
                    quoteChar = c;
                    inToken = true;
                    continue;
                }

                if (char.IsWhiteSpace(c))
                {
                    if (inToken)
                    {
                        tokens.Add(ExpandVariables(current.ToString(), variables));
                        current.Clear();
                        inToken = false;
                    }
                    continue;
                }

                current.Append(c);
                inToken = true;
            }

            if (inToken)
            {
                tokens.Add(ExpandVariables(current.ToString(), variables));
            }

            return tokens;
        }

        private static string ExpandVariables(string token, IReadOnlyDictionary<string, string> variables)
        {
            if (variables == null || variables.Count == 0 || !token.Contains('$'))
                return token;

            var sb = new StringBuilder();
            for (int i = 0; i < token.Length; i++)
            {
                if (token[i] == '$' && i + 1 < token.Length)
                {
                    if (token[i + 1] == '{')
                    {
                        int closeIdx = token.IndexOf('}', i + 2);
                        if (closeIdx > i + 2)
                        {
                            string varName = token.Substring(i + 2, closeIdx - (i + 2));
                            if (variables.TryGetValue(varName, out string val))
                                sb.Append(val);
                            else
                                sb.Append(token.Substring(i, closeIdx - i + 1));
                            i = closeIdx;
                            continue;
                        }
                    }
                    else if (char.IsLetterOrDigit(token[i + 1]) || token[i + 1] == '_')
                    {
                        int start = i + 1;
                        int end = start;
                        while (end < token.Length && (char.IsLetterOrDigit(token[end]) || token[end] == '_'))
                            end++;

                        string varName = token.Substring(start, end - start);
                        if (variables.TryGetValue(varName, out string val))
                            sb.Append(val);
                        else
                            sb.Append('$').Append(varName);

                        i = end - 1;
                        continue;
                    }
                }
                sb.Append(token[i]);
            }
            return sb.ToString();
        }
    }
}
