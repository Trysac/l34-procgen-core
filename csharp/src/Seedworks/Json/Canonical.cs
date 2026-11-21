using System;
using System.Collections.Generic;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace Seedworks.Json;

/// <summary>RFC 8785 (JCS) canonical serialisation restricted to integers (spec §3.3).</summary>
public static class Canonical
{
    /// <summary>Canonical JSON text.</summary>
    public static string Serialize(JsonValue v)
    {
        var sb = new StringBuilder(1024);
        Write(sb, v);
        return sb.ToString();
    }

    /// <summary>Lower-case hex SHA-256 of the canonical UTF-8 bytes.</summary>
    public static string Hash(string canonicalJson)
    {
        byte[] bytes = Encoding.UTF8.GetBytes(canonicalJson);
#if NET
        byte[] h = SHA256.HashData(bytes);
#else
        using var sha = SHA256.Create();
        byte[] h = sha.ComputeHash(bytes);
#endif
        var sb = new StringBuilder(64);
        foreach (byte b in h) sb.Append(b.ToString("x2", CultureInfo.InvariantCulture));
        return sb.ToString();
    }

    private static void Write(StringBuilder sb, JsonValue v)
    {
        switch (v.Kind)
        {
            case JsonKind.Null: sb.Append("null"); break;
            case JsonKind.Bool: sb.Append(v.Int != 0 ? "true" : "false"); break;
            case JsonKind.Int: sb.Append(v.Int.ToString(CultureInfo.InvariantCulture)); break;
            case JsonKind.NonInt: throw new FormatException("non-integer numbers have no canonical form in procgen-result.v1");
            case JsonKind.String: WriteString(sb, v.Str!); break;
            case JsonKind.Array:
                sb.Append('[');
                for (int i = 0; i < v.Items!.Count; i++)
                {
                    if (i > 0) sb.Append(',');
                    Write(sb, v.Items[i]);
                }
                sb.Append(']');
                break;
            case JsonKind.Object:
                var members = v.Members!;
                bool sorted = true;
                for (int i = 1; i < members.Count && sorted; i++) sorted = string.CompareOrdinal(members[i - 1].Key, members[i].Key) < 0;
                if (!sorted)
                {
                    members = new List<KeyValuePair<string, JsonValue>>(members);
                    members.Sort((a, b) => string.CompareOrdinal(a.Key, b.Key));
                }
                sb.Append('{');
                for (int i = 0; i < members.Count; i++)
                {
                    if (i > 0) sb.Append(',');
                    WriteString(sb, members[i].Key);
                    sb.Append(':');
                    Write(sb, members[i].Value);
                }
                sb.Append('}');
                break;
        }
    }

    private static void WriteString(StringBuilder sb, string s)
    {
        sb.Append('"');
        bool plain = true;
        foreach (char c in s)
        {
            if (c < 0x20 || c == '"' || c == '\\') { plain = false; break; }
        }
        if (plain)
        {
            // Fast path: base64 layers are hundreds of KB with nothing to escape.
            sb.Append(s).Append('"');
            return;
        }
        foreach (char c in s)
        {
            switch (c)
            {
                case '"': sb.Append("\\\""); break;
                case '\\': sb.Append("\\\\"); break;
                case '\b': sb.Append("\\b"); break;
                case '\t': sb.Append("\\t"); break;
                case '\n': sb.Append("\\n"); break;
                case '\f': sb.Append("\\f"); break;
                case '\r': sb.Append("\\r"); break;
                default:
                    if (c < 0x20) sb.Append("\\u00").Append(((int)c).ToString("x2", CultureInfo.InvariantCulture));
                    else sb.Append(c);
                    break;
            }
        }
        sb.Append('"');
    }
}
