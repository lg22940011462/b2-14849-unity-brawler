using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace AlleyDock.Verifier
{
    /// <summary>回放文件用的最小 JSON 解析器：对象、数组、字符串、整数、布尔、null。</summary>
    internal static class MiniJson
    {
        public static object Parse(string s)
        {
            int i = 0;
            var v = Value(s, ref i);
            Skip(s, ref i);
            if (i != s.Length) throw new FormatException("JSON 末尾有多余内容，位置 " + i);
            return v;
        }

        private static void Skip(string s, ref int i)
        {
            while (i < s.Length && (char.IsWhiteSpace(s[i]) || s[i] == '\uFEFF')) i++;
        }

        private static void Expect(string s, ref int i, char c)
        {
            Skip(s, ref i);
            if (i >= s.Length || s[i] != c) throw new FormatException("JSON 位置 " + i + " 应为 " + c);
            i++;
        }

        private static bool Accept(string s, ref int i, char c)
        {
            Skip(s, ref i);
            if (i < s.Length && s[i] == c) { i++; return true; }
            return false;
        }

        private static object Value(string s, ref int i)
        {
            Skip(s, ref i);
            if (Accept(s, ref i, '{'))
            {
                var d = new Dictionary<string, object>();
                if (Accept(s, ref i, '}')) return d;
                do
                {
                    Skip(s, ref i);
                    var key = String(s, ref i);
                    Expect(s, ref i, ':');
                    d.Add(key, Value(s, ref i));
                } while (Accept(s, ref i, ','));
                Expect(s, ref i, '}');
                return d;
            }
            if (Accept(s, ref i, '['))
            {
                var l = new List<object>();
                if (Accept(s, ref i, ']')) return l;
                do l.Add(Value(s, ref i)); while (Accept(s, ref i, ','));
                Expect(s, ref i, ']');
                return l;
            }
            if (i < s.Length && s[i] == '"') return String(s, ref i);
            if (Literal(s, ref i, "true")) return true;
            if (Literal(s, ref i, "false")) return false;
            if (Literal(s, ref i, "null")) return null;
            int start = i;
            while (i < s.Length && (char.IsDigit(s[i]) || s[i] == '-')) i++;
            if (i == start) throw new FormatException("JSON 位置 " + i + " 无法识别");
            return int.Parse(s.Substring(start, i - start), CultureInfo.InvariantCulture);
        }

        private static bool Literal(string s, ref int i, string word)
        {
            if (string.CompareOrdinal(s, i, word, 0, word.Length) != 0) return false;
            i += word.Length;
            return true;
        }

        private static string String(string s, ref int i)
        {
            if (s[i] != '"') throw new FormatException("JSON 位置 " + i + " 应为字符串");
            i++;
            var b = new StringBuilder();
            while (s[i] != '"')
            {
                if (s[i] == '\\')
                {
                    i++;
                    switch (s[i])
                    {
                        case 'n': b.Append('\n'); break;
                        case 't': b.Append('\t'); break;
                        case 'u':
                            b.Append((char)int.Parse(s.Substring(i + 1, 4), NumberStyles.HexNumber));
                            i += 4;
                            break;
                        default: b.Append(s[i]); break;
                    }
                }
                else b.Append(s[i]);
                i++;
            }
            i++;
            return b.ToString();
        }
    }
}
