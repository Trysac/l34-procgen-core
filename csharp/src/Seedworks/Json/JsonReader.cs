using System;
using System.Collections.Generic;
using System.Text;

namespace Seedworks.Json;

/// <summary>Failure of the strict parser; <see cref="Code"/> is the spec error code.</summary>
public sealed class JsonParseException : Exception
{
    /// <summary>"json", "depth" or "duplicate_key" (spec §2.1).</summary>
    public string Code { get; }
    /// <summary>Creates the exception.</summary>
    public JsonParseException(string code) : base(code) { Code = code; }
}

/// <summary>
/// Strict RFC 8259 recursive-descent parser (spec §2.1). The C++ implementation
/// (cpp/src/json.cpp) follows the same steps so both accept and reject exactly the same inputs
/// with the same first error.
/// </summary>
public sealed class JsonReader
{
    /// <summary>Maximum nesting depth (top-level container = 1).</summary>
    public const int MaxDepth = 16;

    private readonly byte[] _b;
    private int _p;

    private JsonReader(byte[] bytes) { _b = bytes; }

    /// <summary>Parses a complete document.</summary>
    public static JsonValue Parse(byte[] bytes)
    {
        var r = new JsonReader(bytes);
        r.Ws();
        var v = r.Value(0);
        r.Ws();
        if (r._p != r._b.Length) throw new JsonParseException("json");
        return v;
    }

    private static JsonParseException Fail() => new("json");

    private void Ws()
    {
        while (_p < _b.Length)
        {
            byte c = _b[_p];
            if (c == 0x20 || c == 0x09 || c == 0x0A || c == 0x0D) _p++;
            else break;
        }
    }

    private JsonValue Value(int depth)
    {
        if (_p >= _b.Length) throw Fail();
        byte c = _b[_p];
        switch (c)
        {
            case (byte)'{': return Obj(depth + 1);
            case (byte)'[': return Arr(depth + 1);
            case (byte)'"': return JsonValue.Of(Str());
            case (byte)'t': Lit("true"); return JsonValue.True;
            case (byte)'f': Lit("false"); return JsonValue.False;
            case (byte)'n': Lit("null"); return JsonValue.Null;
            default:
                if (c == (byte)'-' || (c >= (byte)'0' && c <= (byte)'9')) return Num();
                throw Fail();
        }
    }

    private void Lit(string word)
    {
        if (_p + word.Length > _b.Length) throw Fail();
        for (int i = 0; i < word.Length; i++)
        {
            if (_b[_p + i] != (byte)word[i]) throw Fail();
        }
        _p += word.Length;
    }

    private JsonValue Obj(int depth)
    {
        if (depth > MaxDepth) throw new JsonParseException("depth");
        _p++; // {
        var o = JsonValue.NewObject();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        Ws();
        if (_p < _b.Length && _b[_p] == (byte)'}') { _p++; return o; }
        while (true)
        {
            Ws();
            if (_p >= _b.Length || _b[_p] != (byte)'"') throw Fail();
            string key = Str();
            if (!seen.Add(key)) throw new JsonParseException("duplicate_key");
            Ws();
            if (_p >= _b.Length || _b[_p] != (byte)':') throw Fail();
            _p++;
            Ws();
            var v = Value(depth);
            o.Members!.Add(new KeyValuePair<string, JsonValue>(key, v));
            Ws();
            if (_p >= _b.Length) throw Fail();
            if (_b[_p] == (byte)',') { _p++; continue; }
            if (_b[_p] == (byte)'}') { _p++; return o; }
            throw Fail();
        }
    }

    private JsonValue Arr(int depth)
    {
        if (depth > MaxDepth) throw new JsonParseException("depth");
        _p++; // [
        var a = JsonValue.NewArray();
        Ws();
        if (_p < _b.Length && _b[_p] == (byte)']') { _p++; return a; }
        while (true)
        {
            Ws();
            a.Items!.Add(Value(depth));
            Ws();
            if (_p >= _b.Length) throw Fail();
            if (_b[_p] == (byte)',') { _p++; continue; }
            if (_b[_p] == (byte)']') { _p++; return a; }
            throw Fail();
        }
    }

    private JsonValue Num()
    {
        int start = _p;
        bool neg = false;
        if (_b[_p] == (byte)'-') { neg = true; _p++; }
        if (_p >= _b.Length) throw Fail();
        if (_b[_p] == (byte)'0') { _p++; }
        else if (_b[_p] >= (byte)'1' && _b[_p] <= (byte)'9') { while (_p < _b.Length && IsDigit(_b[_p])) _p++; }
        else throw Fail();
        int intEnd = _p;
        bool isInt = true;
        if (_p < _b.Length && _b[_p] == (byte)'.')
        {
            isInt = false; _p++;
            if (_p >= _b.Length || !IsDigit(_b[_p])) throw Fail();
            while (_p < _b.Length && IsDigit(_b[_p])) _p++;
        }
        if (_p < _b.Length && (_b[_p] == (byte)'e' || _b[_p] == (byte)'E'))
        {
            isInt = false; _p++;
            if (_p < _b.Length && (_b[_p] == (byte)'+' || _b[_p] == (byte)'-')) _p++;
            if (_p >= _b.Length || !IsDigit(_b[_p])) throw Fail();
            while (_p < _b.Length && IsDigit(_b[_p])) _p++;
        }
        string raw = Encoding.ASCII.GetString(_b, start, _p - start);
        if (!isInt) return JsonValue.NonInteger(raw);
        // Accumulate as a negative number so i64.MinValue fits.
        long acc = 0;
        int digitsStart = neg ? start + 1 : start;
        for (int i = digitsStart; i < intEnd; i++)
        {
            int d = _b[i] - '0';
            if (acc < (long.MinValue + d) / 10) return JsonValue.NonInteger(raw);
            acc = (acc * 10) - d;
        }
        if (!neg)
        {
            if (acc == long.MinValue) return JsonValue.NonInteger(raw);
            acc = -acc;
        }
        return JsonValue.Of(acc);
    }

    private static bool IsDigit(byte c) => c >= (byte)'0' && c <= (byte)'9';

    private static int Hex(byte c)
    {
        if (c >= (byte)'0' && c <= (byte)'9') return c - '0';
        if (c >= (byte)'a' && c <= (byte)'f') return c - 'a' + 10;
        if (c >= (byte)'A' && c <= (byte)'F') return c - 'A' + 10;
        return -1;
    }

    private int Hex4()
    {
        if (_p + 4 > _b.Length) throw Fail();
        int v = 0;
        for (int i = 0; i < 4; i++)
        {
            int h = Hex(_b[_p + i]);
            if (h < 0) throw Fail();
            v = (v << 4) | h;
        }
        _p += 4;
        return v;
    }

    private string Str()
    {
        _p++; // opening quote
        var sb = new StringBuilder();
        while (true)
        {
            if (_p >= _b.Length) throw Fail();
            byte c = _b[_p];
            if (c == (byte)'"') { _p++; return sb.ToString(); }
            if (c < 0x20) throw Fail();
            if (c == (byte)'\\')
            {
                _p++;
                if (_p >= _b.Length) throw Fail();
                byte e = _b[_p++];
                switch (e)
                {
                    case (byte)'"': sb.Append('"'); break;
                    case (byte)'\\': sb.Append('\\'); break;
                    case (byte)'/': sb.Append('/'); break;
                    case (byte)'b': sb.Append('\b'); break;
                    case (byte)'f': sb.Append('\f'); break;
                    case (byte)'n': sb.Append('\n'); break;
                    case (byte)'r': sb.Append('\r'); break;
                    case (byte)'t': sb.Append('\t'); break;
                    case (byte)'u':
                        int u = Hex4();
                        if (u >= 0xD800 && u <= 0xDBFF)
                        {
                            if (_p + 2 > _b.Length || _b[_p] != (byte)'\\' || _b[_p + 1] != (byte)'u') throw Fail();
                            _p += 2;
                            int lo = Hex4();
                            if (lo < 0xDC00 || lo > 0xDFFF) throw Fail();
                            sb.Append((char)u).Append((char)lo);
                        }
                        else if (u >= 0xDC00 && u <= 0xDFFF) throw Fail();
                        else sb.Append((char)u);
                        break;
                    default: throw Fail();
                }
                continue;
            }
            if (c < 0x80) { sb.Append((char)c); _p++; continue; }
            int cp = Utf8(ref _p);
            if (cp >= 0x10000)
            {
                cp -= 0x10000;
                sb.Append((char)(0xD800 + (cp >> 10))).Append((char)(0xDC00 + (cp & 0x3FF)));
            }
            else sb.Append((char)cp);
        }
    }

    /// <summary>Decodes one well-formed UTF-8 sequence (Unicode Table 3-7).</summary>
    private int Utf8(ref int p)
    {
        byte b0 = _b[p];
        int need; int cp; int min;
        if (b0 >= 0xC2 && b0 <= 0xDF) { need = 1; cp = b0 & 0x1F; min = 0x80; }
        else if (b0 >= 0xE0 && b0 <= 0xEF) { need = 2; cp = b0 & 0x0F; min = 0x800; }
        else if (b0 >= 0xF0 && b0 <= 0xF4) { need = 3; cp = b0 & 0x07; min = 0x10000; }
        else throw Fail();
        if (p + need >= _b.Length) throw Fail();
        for (int i = 1; i <= need; i++)
        {
            byte bx = _b[p + i];
            if ((bx & 0xC0) != 0x80) throw Fail();
            cp = (cp << 6) | (bx & 0x3F);
        }
        if (cp < min || cp > 0x10FFFF || (cp >= 0xD800 && cp <= 0xDFFF)) throw Fail();
        p += need + 1;
        return cp;
    }
}
