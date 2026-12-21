// Json: a small JSON reader and writer for the map definitions and base-bar files.
//
// JsonUtility can't read keys such as "zh-Hans" or keep fields it doesn't know, and the project has no
// Newtonsoft. Values parse to Dictionary<string, object> (key order kept), List<object>, string, double,
// bool or null.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace LB8P
{
    public sealed class JObj : Dictionary<string, object>
    {
        public readonly List<string> Order = new List<string>();
        public new object this[string k]
        {
            get => TryGetValue(k, out var v) ? v : null;
            set { if (!ContainsKey(k)) Order.Add(k); base[k] = value; }
        }
        public JObj Obj(string k) => this[k] as JObj;
        public List<object> Arr(string k) => this[k] as List<object>;
        public string Str(string k, string def = null) => this[k] as string ?? def;
        public double Num(string k, double def = 0) =>
            this[k] switch { double d => d, long l => l, int i => i, float f => f, _ => def };
        public bool Bool(string k, bool def = false) => this[k] is bool b ? b : def;
    }

    public static class Json
    {
        public static object Parse(string s)
        {
            int i = 0;
            var v = Value(s, ref i);
            Ws(s, ref i);
            if (i != s.Length) throw new FormatException($"JSON: trailing text at {i}");
            return v;
        }

        public static JObj ParseObj(string s) => Parse(s) as JObj ?? throw new FormatException("JSON: not an object");

        static void Ws(string s, ref int i) { while (i < s.Length && char.IsWhiteSpace(s[i])) i++; }

        static object Value(string s, ref int i)
        {
            Ws(s, ref i);
            if (i >= s.Length) throw new FormatException("JSON: unexpected end");
            char c = s[i];
            if (c == '{')
            {
                var o = new JObj(); i++; Ws(s, ref i);
                if (s[i] == '}') { i++; return o; }
                while (true)
                {
                    Ws(s, ref i);
                    var k = Str(s, ref i); Ws(s, ref i);
                    if (s[i++] != ':') throw new FormatException($"JSON: ':' expected at {i - 1}");
                    o[k] = Value(s, ref i); Ws(s, ref i);
                    if (s[i] == ',') { i++; continue; }
                    if (s[i] == '}') { i++; return o; }
                    throw new FormatException($"JSON: ',' or '}}' expected at {i}");
                }
            }
            if (c == '[')
            {
                var a = new List<object>(); i++; Ws(s, ref i);
                if (s[i] == ']') { i++; return a; }
                while (true)
                {
                    a.Add(Value(s, ref i)); Ws(s, ref i);
                    if (s[i] == ',') { i++; continue; }
                    if (s[i] == ']') { i++; return a; }
                    throw new FormatException($"JSON: ',' or ']' expected at {i}");
                }
            }
            if (c == '"') return Str(s, ref i);
            if (s.Length - i >= 4 && string.CompareOrdinal(s, i, "true", 0, 4) == 0) { i += 4; return true; }
            if (s.Length - i >= 5 && string.CompareOrdinal(s, i, "false", 0, 5) == 0) { i += 5; return false; }
            if (s.Length - i >= 4 && string.CompareOrdinal(s, i, "null", 0, 4) == 0) { i += 4; return null; }
            int st = i;
            while (i < s.Length && "+-0123456789.eE".IndexOf(s[i]) >= 0) i++;
            if (st == i) throw new FormatException($"JSON: bad value at {i}");
            return double.Parse(s.Substring(st, i - st), NumberStyles.Float, CultureInfo.InvariantCulture);
        }

        static string Str(string s, ref int i)
        {
            if (s[i] != '"') throw new FormatException($"JSON: string expected at {i}");
            i++;
            var sb = new StringBuilder();
            while (s[i] != '"')
            {
                char c = s[i++];
                if (c != '\\') { sb.Append(c); continue; }
                char e = s[i++];
                switch (e)
                {
                    case 'n': sb.Append('\n'); break;
                    case 't': sb.Append('\t'); break;
                    case 'r': sb.Append('\r'); break;
                    case 'b': sb.Append('\b'); break;
                    case 'f': sb.Append('\f'); break;
                    case 'u': sb.Append((char)Convert.ToInt32(s.Substring(i, 4), 16)); i += 4; break;
                    default: sb.Append(e); break;
                }
            }
            i++;
            return sb.ToString();
        }

        public static string Write(object v, bool pretty = true)
        {
            var sb = new StringBuilder();
            W(sb, v, pretty, 0);
            return sb.ToString();
        }

        static void Nl(StringBuilder sb, bool pretty, int d) { if (pretty) sb.Append('\n').Append(' ', d * 2); }

        static void W(StringBuilder sb, object v, bool pretty, int d)
        {
            switch (v)
            {
                case null: sb.Append("null"); break;
                case bool b: sb.Append(b ? "true" : "false"); break;
                case string s: Q(sb, s); break;
                case double x: sb.Append(Num(x)); break;
                case float x: sb.Append(Num(x)); break;
                case int x: sb.Append(x.ToString(CultureInfo.InvariantCulture)); break;
                case long x: sb.Append(x.ToString(CultureInfo.InvariantCulture)); break;
                case JObj o:
                    sb.Append('{');
                    for (int n = 0; n < o.Order.Count; n++)
                    {
                        if (n > 0) sb.Append(',');
                        Nl(sb, pretty, d + 1); Q(sb, o.Order[n]); sb.Append(pretty ? ": " : ":");
                        W(sb, o[o.Order[n]], pretty, d + 1);
                    }
                    if (o.Order.Count > 0) Nl(sb, pretty, d);
                    sb.Append('}');
                    break;
                case System.Collections.IEnumerable e:
                    var items = e.Cast<object>().ToList();
                    bool flat = items.All(x => !(x is JObj) && !(x is List<object>));
                    sb.Append('[');
                    for (int n = 0; n < items.Count; n++)
                    {
                        if (n > 0) sb.Append(flat && pretty ? ", " : ",");
                        if (!flat) Nl(sb, pretty, d + 1);
                        W(sb, items[n], pretty, d + 1);
                    }
                    if (!flat && items.Count > 0) Nl(sb, pretty, d);
                    sb.Append(']');
                    break;
                default: Q(sb, v.ToString()); break;
            }
        }

        static string Num(double x) =>
            Math.Abs(x - Math.Round(x)) < 1e-9 && Math.Abs(x) < 1e15
                ? ((long)Math.Round(x)).ToString(CultureInfo.InvariantCulture)
                : Math.Round(x, 6).ToString("0.######", CultureInfo.InvariantCulture);

        static void Q(StringBuilder sb, string s)
        {
            sb.Append('"');
            foreach (char c in s)
            {
                switch (c)
                {
                    case '"': sb.Append("\\\""); break;
                    case '\\': sb.Append("\\\\"); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\r': sb.Append("\\r"); break;
                    case '\t': sb.Append("\\t"); break;
                    default:
                        if (c < 0x20) sb.Append("\\u").Append(((int)c).ToString("x4"));
                        else sb.Append(c);
                        break;
                }
            }
            sb.Append('"');
        }
    }
}
