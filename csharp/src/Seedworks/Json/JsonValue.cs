using System;
using System.Collections.Generic;

namespace Seedworks.Json;

/// <summary>Kinds of JSON values. Numbers are split into integers (fit in i64) and the rest.</summary>
public enum JsonKind
{
    /// <summary>null</summary>
    Null,
    /// <summary>true/false</summary>
    Bool,
    /// <summary>integer token that fits in i64</summary>
    Int,
    /// <summary>any other number (fraction, exponent or out of i64 range)</summary>
    NonInt,
    /// <summary>string</summary>
    String,
    /// <summary>array</summary>
    Array,
    /// <summary>object (keys keep insertion order; canonical output sorts them)</summary>
    Object,
}

/// <summary>Minimal immutable-after-build JSON tree used for requests and results.</summary>
public sealed class JsonValue
{
    /// <summary>Kind of this value.</summary>
    public JsonKind Kind { get; }
    /// <summary>Integer value (Int) or 0/1 (Bool).</summary>
    public long Int { get; }
    /// <summary>String value (String) or the raw token (NonInt).</summary>
    public string? Str { get; }
    /// <summary>Array items.</summary>
    public List<JsonValue>? Items { get; }
    /// <summary>Object members in insertion order.</summary>
    public List<KeyValuePair<string, JsonValue>>? Members { get; }

    private JsonValue(JsonKind kind, long i = 0, string? s = null, List<JsonValue>? items = null, List<KeyValuePair<string, JsonValue>>? members = null)
    {
        Kind = kind; Int = i; Str = s; Items = items; Members = members;
    }

    /// <summary>The null value.</summary>
    public static readonly JsonValue Null = new(JsonKind.Null);
    /// <summary>true</summary>
    public static readonly JsonValue True = new(JsonKind.Bool, 1);
    /// <summary>false</summary>
    public static readonly JsonValue False = new(JsonKind.Bool, 0);

    /// <summary>Integer.</summary>
    public static JsonValue Of(long v) => new(JsonKind.Int, v);
    /// <summary>String.</summary>
    public static JsonValue Of(string s) => new(JsonKind.String, 0, s);
    /// <summary>Boolean.</summary>
    public static JsonValue Of(bool b) => b ? True : False;
    /// <summary>Non-integer number, kept as its raw token.</summary>
    public static JsonValue NonInteger(string raw) => new(JsonKind.NonInt, 0, raw);
    /// <summary>New empty array.</summary>
    public static JsonValue NewArray() => new(JsonKind.Array, items: new List<JsonValue>());
    /// <summary>New empty object.</summary>
    public static JsonValue NewObject() => new(JsonKind.Object, members: new List<KeyValuePair<string, JsonValue>>());

    /// <summary>Appends to an array.</summary>
    public JsonValue Add(JsonValue v) { Items!.Add(v); return this; }
    /// <summary>Appends an integer to an array.</summary>
    public JsonValue Add(long v) => Add(Of(v));
    /// <summary>Appends a string to an array.</summary>
    public JsonValue Add(string v) => Add(Of(v));

    /// <summary>Sets an object member (replaces an existing key).</summary>
    public JsonValue Set(string key, JsonValue v)
    {
        var m = Members!;
        for (int i = 0; i < m.Count; i++)
        {
            if (string.Equals(m[i].Key, key, StringComparison.Ordinal)) { m[i] = new KeyValuePair<string, JsonValue>(key, v); return this; }
        }
        m.Add(new KeyValuePair<string, JsonValue>(key, v));
        return this;
    }
    /// <summary>Sets an integer member.</summary>
    public JsonValue Set(string key, long v) => Set(key, Of(v));
    /// <summary>Sets a string member.</summary>
    public JsonValue Set(string key, string v) => Set(key, Of(v));

    /// <summary>Looks up an object member.</summary>
    public JsonValue? Get(string key)
    {
        if (Members is null) return null;
        foreach (var kv in Members)
        {
            if (string.Equals(kv.Key, key, StringComparison.Ordinal)) return kv.Value;
        }
        return null;
    }
}
