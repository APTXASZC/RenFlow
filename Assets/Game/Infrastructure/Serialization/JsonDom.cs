using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace Nindoryu.Infrastructure.Serialization
{
    public enum JsonValueType
    {
        Null = 0,
        Boolean = 1,
        Integer = 2,
        Float = 3,
        String = 4,
        Array = 5,
        Object = 6
    }

    /// <summary>
    /// 零外部依赖、完整支持 64 位整数精度与确定性输出的 RFC-8259 JSON DOM。
    /// </summary>
    public sealed class JsonValue
    {
        public static readonly JsonValue Null = new JsonValue(JsonValueType.Null);

        public JsonValueType Type { get; }
        private readonly bool _boolValue;
        private readonly long _intValue;
        private readonly double _floatValue;
        private readonly string _stringValue;
        private readonly List<JsonValue> _arrayValue;
        private readonly JsonObject _objectValue;

        private JsonValue(JsonValueType type)
        {
            Type = type;
        }

        public JsonValue(bool value)
        {
            Type = JsonValueType.Boolean;
            _boolValue = value;
        }

        public JsonValue(long value)
        {
            Type = JsonValueType.Integer;
            _intValue = value;
            _floatValue = value;
        }

        public JsonValue(int value) : this((long)value) { }

        public JsonValue(double value)
        {
            if (double.IsNaN(value) || double.IsInfinity(value))
            {
                throw new ArgumentException("JSON does not support NaN or Infinity.", nameof(value));
            }

            Type = JsonValueType.Float;
            _floatValue = value;
        }

        public JsonValue(string value)
        {
            if (value == null)
            {
                Type = JsonValueType.Null;
            }
            else
            {
                Type = JsonValueType.String;
                _stringValue = value;
            }
        }

        public JsonValue(List<JsonValue> items)
        {
            Type = JsonValueType.Array;
            _arrayValue = items ?? new List<JsonValue>();
        }

        public JsonValue(JsonObject obj)
        {
            Type = JsonValueType.Object;
            _objectValue = obj ?? new JsonObject();
        }

        public bool IsNull => Type == JsonValueType.Null;

        public bool AsBool()
        {
            if (Type != JsonValueType.Boolean) throw new InvalidOperationException("Expected JSON boolean, got " + Type);
            return _boolValue;
        }

        public int AsInt()
        {
            return checked((int)AsLong());
        }

        public long AsLong()
        {
            if (Type == JsonValueType.Integer) return _intValue;
            if (Type == JsonValueType.Float) return checked((long)_floatValue);
            throw new InvalidOperationException("Expected JSON integer, got " + Type);
        }

        public double AsDouble()
        {
            if (Type == JsonValueType.Float) return _floatValue;
            if (Type == JsonValueType.Integer) return _intValue;
            throw new InvalidOperationException("Expected JSON number, got " + Type);
        }

        public string AsString()
        {
            if (Type == JsonValueType.Null) return null;
            if (Type != JsonValueType.String) throw new InvalidOperationException("Expected JSON string, got " + Type);
            return _stringValue;
        }

        public List<JsonValue> AsArray()
        {
            if (Type != JsonValueType.Array) throw new InvalidOperationException("Expected JSON array, got " + Type);
            return _arrayValue;
        }

        public JsonObject AsObject()
        {
            if (Type != JsonValueType.Object) throw new InvalidOperationException("Expected JSON object, got " + Type);
            return _objectValue;
        }

        public static JsonValue Parse(string json)
        {
            return new JsonParser(json).ParseRoot();
        }

        public string ToJsonString(bool prettyPrint = true)
        {
            StringBuilder sb = new StringBuilder(256);
            WriteTo(sb, prettyPrint, 0);
            return sb.ToString();
        }

        internal void WriteTo(StringBuilder sb, bool prettyPrint, int indentLevel)
        {
            switch (Type)
            {
                case JsonValueType.Null:
                    sb.Append("null");
                    break;
                case JsonValueType.Boolean:
                    sb.Append(_boolValue ? "true" : "false");
                    break;
                case JsonValueType.Integer:
                    sb.Append(_intValue.ToString(CultureInfo.InvariantCulture));
                    break;
                case JsonValueType.Float:
                    string formatted = _floatValue.ToString("G17", CultureInfo.InvariantCulture);
                    if (formatted.IndexOf('.') < 0 && formatted.IndexOf('E') < 0 && formatted.IndexOf('e') < 0)
                    {
                        formatted += ".0";
                    }
                    sb.Append(formatted);
                    break;
                case JsonValueType.String:
                    WriteEscapedString(sb, _stringValue);
                    break;
                case JsonValueType.Array:
                    WriteArray(sb, _arrayValue, prettyPrint, indentLevel);
                    break;
                case JsonValueType.Object:
                    _objectValue.WriteTo(sb, prettyPrint, indentLevel);
                    break;
            }
        }

        private static void WriteArray(StringBuilder sb, List<JsonValue> list, bool prettyPrint, int indentLevel)
        {
            sb.Append('[');
            if (list.Count == 0)
            {
                sb.Append(']');
                return;
            }

            for (int i = 0; i < list.Count; i++)
            {
                if (i > 0) sb.Append(',');
                if (prettyPrint)
                {
                    sb.Append('\n');
                    AppendIndent(sb, indentLevel + 1);
                }
                (list[i] ?? Null).WriteTo(sb, prettyPrint, indentLevel + 1);
            }

            if (prettyPrint)
            {
                sb.Append('\n');
                AppendIndent(sb, indentLevel);
            }
            sb.Append(']');
        }

        internal static void WriteEscapedString(StringBuilder sb, string value)
        {
            sb.Append('"');
            for (int i = 0; i < value.Length; i++)
            {
                char ch = value[i];
                switch (ch)
                {
                    case '"': sb.Append("\\\""); break;
                    case '\\': sb.Append("\\\\"); break;
                    case '\b': sb.Append("\\b"); break;
                    case '\f': sb.Append("\\f"); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\r': sb.Append("\\r"); break;
                    case '\t': sb.Append("\\t"); break;
                    default:
                        if (ch < 0x20)
                        {
                            sb.Append("\\u");
                            sb.Append(((int)ch).ToString("x4", CultureInfo.InvariantCulture));
                        }
                        else
                        {
                            sb.Append(ch);
                        }
                        break;
                }
            }
            sb.Append('"');
        }

        internal static void AppendIndent(StringBuilder sb, int level)
        {
            for (int i = 0; i < level; i++)
            {
                sb.Append("  ");
            }
        }
    }

    /// <summary>
    /// 保持键插入顺序的确定性 JSON 对象容器。
    /// </summary>
    public sealed class JsonObject
    {
        private readonly List<string> _keyOrder = new List<string>();
        private readonly Dictionary<string, JsonValue> _map = new Dictionary<string, JsonValue>(StringComparer.Ordinal);

        public int Count => _keyOrder.Count;
        public IReadOnlyList<string> Keys => _keyOrder;

        public bool ContainsKey(string key) => _map.ContainsKey(key);

        public JsonValue this[string key]
        {
            get => _map[key];
            set => Set(key, value);
        }

        public JsonObject Set(string key, JsonValue value)
        {
            if (key == null) throw new ArgumentNullException(nameof(key));
            if (!_map.ContainsKey(key))
            {
                _keyOrder.Add(key);
            }

            _map[key] = value ?? JsonValue.Null;
            return this;
        }

        public JsonObject Set(string key, string value) => Set(key, new JsonValue(value));
        public JsonObject Set(string key, int value) => Set(key, new JsonValue(value));
        public JsonObject Set(string key, long value) => Set(key, new JsonValue(value));
        public JsonObject Set(string key, double value) => Set(key, new JsonValue(value));
        public JsonObject Set(string key, bool value) => Set(key, new JsonValue(value));
        public JsonObject Set(string key, JsonObject value) => Set(key, value == null ? JsonValue.Null : new JsonValue(value));
        public JsonObject Set(string key, List<JsonValue> value) => Set(key, value == null ? JsonValue.Null : new JsonValue(value));

        public bool TryGetValue(string key, out JsonValue value) => _map.TryGetValue(key, out value);

        public string GetRequiredString(string key)
        {
            if (!_map.TryGetValue(key, out JsonValue val) || val.IsNull)
            {
                throw new InvalidOperationException("Missing required string property: " + key);
            }
            return val.AsString();
        }

        public string GetOptionalString(string key, string fallback = "")
        {
            if (!_map.TryGetValue(key, out JsonValue val) || val.IsNull) return fallback;
            return val.AsString();
        }

        public int GetRequiredInt(string key)
        {
            if (!_map.TryGetValue(key, out JsonValue val)) throw new InvalidOperationException("Missing required int property: " + key);
            return val.AsInt();
        }

        public long GetRequiredLong(string key)
        {
            if (!_map.TryGetValue(key, out JsonValue val)) throw new InvalidOperationException("Missing required long property: " + key);
            return val.AsLong();
        }

        public double GetRequiredDouble(string key)
        {
            if (!_map.TryGetValue(key, out JsonValue val)) throw new InvalidOperationException("Missing required double property: " + key);
            return val.AsDouble();
        }

        public bool GetRequiredBool(string key)
        {
            if (!_map.TryGetValue(key, out JsonValue val)) throw new InvalidOperationException("Missing required bool property: " + key);
            return val.AsBool();
        }

        public JsonObject GetRequiredObject(string key)
        {
            if (!_map.TryGetValue(key, out JsonValue val)) throw new InvalidOperationException("Missing required object property: " + key);
            return val.AsObject();
        }

        public List<JsonValue> GetRequiredArray(string key)
        {
            if (!_map.TryGetValue(key, out JsonValue val)) throw new InvalidOperationException("Missing required array property: " + key);
            return val.AsArray();
        }

        public List<string> GetRequiredStringList(string key)
        {
            List<JsonValue> raw = GetRequiredArray(key);
            List<string> result = new List<string>(raw.Count);
            for (int i = 0; i < raw.Count; i++)
            {
                result.Add(raw[i].AsString());
            }
            return result;
        }

        public string ToJsonString(bool prettyPrint = true)
        {
            return new JsonValue(this).ToJsonString(prettyPrint);
        }

        internal void WriteTo(StringBuilder sb, bool prettyPrint, int indentLevel)
        {
            sb.Append('{');
            if (_keyOrder.Count == 0)
            {
                sb.Append('}');
                return;
            }

            for (int i = 0; i < _keyOrder.Count; i++)
            {
                if (i > 0) sb.Append(',');
                if (prettyPrint)
                {
                    sb.Append('\n');
                    JsonValue.AppendIndent(sb, indentLevel + 1);
                }

                string key = _keyOrder[i];
                JsonValue.WriteEscapedString(sb, key);
                sb.Append(prettyPrint ? ": " : ":");
                (_map[key] ?? JsonValue.Null).WriteTo(sb, prettyPrint, indentLevel + 1);
            }

            if (prettyPrint)
            {
                sb.Append('\n');
                JsonValue.AppendIndent(sb, indentLevel);
            }
            sb.Append('}');
        }
    }

    internal sealed class JsonParser
    {
        private readonly string _text;
        private int _pos;

        public JsonParser(string text)
        {
            _text = text ?? throw new ArgumentNullException(nameof(text));
            if (_text.Length > 0 && _text[0] == '\uFEFF')
            {
                _pos = 1; // 兼容带 UTF-8 BOM 的配置文件
            }
        }

        public JsonValue ParseRoot()
        {
            SkipWhitespace();
            JsonValue value = ParseValue();
            SkipWhitespace();
            if (_pos < _text.Length)
            {
                throw Error("Unexpected trailing characters after JSON root.");
            }
            return value;
        }

        private JsonValue ParseValue()
        {
            SkipWhitespace();
            if (_pos >= _text.Length) throw Error("Unexpected end of JSON input.");

            char ch = _text[_pos];
            switch (ch)
            {
                case '{': return new JsonValue(ParseObject());
                case '[': return new JsonValue(ParseArray());
                case '"': return new JsonValue(ParseString());
                case 't': return ParseLiteral("true", new JsonValue(true));
                case 'f': return ParseLiteral("false", new JsonValue(false));
                case 'n': return ParseLiteral("null", JsonValue.Null);
                default:
                    if (ch == '-' || (ch >= '0' && ch <= '9'))
                    {
                        return ParseNumber();
                    }
                    throw Error("Unexpected character '" + ch + "'.");
            }
        }

        private JsonObject ParseObject()
        {
            Expect('{');
            JsonObject obj = new JsonObject();
            SkipWhitespace();

            if (Peek('}'))
            {
                _pos++;
                return obj;
            }

            while (true)
            {
                SkipWhitespace();
                string key = ParseString();
                SkipWhitespace();
                Expect(':');
                JsonValue val = ParseValue();
                obj.Set(key, val);
                SkipWhitespace();

                if (Peek('}'))
                {
                    _pos++;
                    return obj;
                }

                Expect(',');
            }
        }

        private List<JsonValue> ParseArray()
        {
            Expect('[');
            List<JsonValue> list = new List<JsonValue>();
            SkipWhitespace();

            if (Peek(']'))
            {
                _pos++;
                return list;
            }

            while (true)
            {
                list.Add(ParseValue());
                SkipWhitespace();

                if (Peek(']'))
                {
                    _pos++;
                    return list;
                }

                Expect(',');
            }
        }

        private string ParseString()
        {
            Expect('"');
            StringBuilder sb = new StringBuilder();
            while (_pos < _text.Length)
            {
                char ch = _text[_pos++];
                if (ch == '"')
                {
                    return sb.ToString();
                }

                if (ch == '\\')
                {
                    if (_pos >= _text.Length) throw Error("Unterminated escape sequence.");
                    char esc = _text[_pos++];
                    switch (esc)
                    {
                        case '"': sb.Append('"'); break;
                        case '\\': sb.Append('\\'); break;
                        case '/': sb.Append('/'); break;
                        case 'b': sb.Append('\b'); break;
                        case 'f': sb.Append('\f'); break;
                        case 'n': sb.Append('\n'); break;
                        case 'r': sb.Append('\r'); break;
                        case 't': sb.Append('\t'); break;
                        case 'u':
                            if (_pos + 4 > _text.Length) throw Error("Invalid unicode escape.");
                            string hex = _text.Substring(_pos, 4);
                            if (!int.TryParse(hex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out int code))
                            {
                                throw Error("Invalid unicode hex escape: " + hex);
                            }
                            sb.Append((char)code);
                            _pos += 4;
                            break;
                        default:
                            throw Error("Invalid escape character '\\" + esc + "'.");
                    }
                }
                else if (ch < 0x20)
                {
                    throw Error("Unescaped control character in JSON string.");
                }
                else
                {
                    sb.Append(ch);
                }
            }

            throw Error("Unterminated JSON string.");
        }

        private JsonValue ParseNumber()
        {
            int start = _pos;
            bool isFloat = false;

            if (Peek('-')) _pos++;
            if (_pos >= _text.Length || !IsDigit(_text[_pos])) throw Error("Invalid number format.");

            if (_text[_pos] == '0')
            {
                _pos++;
            }
            else
            {
                while (_pos < _text.Length && IsDigit(_text[_pos])) _pos++;
            }

            if (Peek('.'))
            {
                isFloat = true;
                _pos++;
                if (_pos >= _text.Length || !IsDigit(_text[_pos])) throw Error("Expected digit after decimal point.");
                while (_pos < _text.Length && IsDigit(_text[_pos])) _pos++;
            }

            if (Peek('e') || Peek('E'))
            {
                isFloat = true;
                _pos++;
                if (Peek('+') || Peek('-')) _pos++;
                if (_pos >= _text.Length || !IsDigit(_text[_pos])) throw Error("Expected digit in exponent.");
                while (_pos < _text.Length && IsDigit(_text[_pos])) _pos++;
            }

            string token = _text.Substring(start, _pos - start);
            if (!isFloat && long.TryParse(token, NumberStyles.Integer, CultureInfo.InvariantCulture, out long longVal))
            {
                return new JsonValue(longVal);
            }

            if (double.TryParse(token, NumberStyles.Float, CultureInfo.InvariantCulture, out double doubleVal))
            {
                return new JsonValue(doubleVal);
            }

            throw Error("Failed to parse JSON number: " + token);
        }

        private JsonValue ParseLiteral(string literal, JsonValue result)
        {
            if (_pos + literal.Length > _text.Length ||
                string.CompareOrdinal(_text, _pos, literal, 0, literal.Length) != 0)
            {
                throw Error("Expected literal '" + literal + "'.");
            }

            _pos += literal.Length;
            return result;
        }

        private void SkipWhitespace()
        {
            while (_pos < _text.Length)
            {
                char ch = _text[_pos];
                if (ch == ' ' || ch == '\t' || ch == '\r' || ch == '\n')
                {
                    _pos++;
                }
                else
                {
                    break;
                }
            }
        }

        private bool Peek(char expected) => _pos < _text.Length && _text[_pos] == expected;

        private void Expect(char expected)
        {
            if (!Peek(expected))
            {
                throw Error("Expected '" + expected + "'.");
            }
            _pos++;
        }

        private static bool IsDigit(char ch) => ch >= '0' && ch <= '9';

        private FormatException Error(string message)
        {
            return new FormatException("JSON parse error at index " + _pos + ": " + message);
        }
    }
}
