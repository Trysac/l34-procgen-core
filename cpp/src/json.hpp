// Strict RFC 8259 parser (spec 2.1) and RFC 8785 canonical writer (spec 3.3).
#pragma once

#include <cstdint>
#include <string>
#include <string_view>
#include <vector>

namespace sw::json {

struct Member;

struct Value {
  enum class Kind : std::uint8_t { null_, boolean, integer, number, string, array, object };
  Kind kind = Kind::null_;
  bool b = false;
  std::int64_t i = 0;
  std::string s;  // string contents (UTF-8), or the raw token of a non-integer number
  std::vector<Value> arr;
  std::vector<Member> obj;  // insertion order, keys unique

  Value() = default;
  static Value null();
  static Value boolean_(bool v);
  static Value integer(std::int64_t v);
  static Value string(std::string v);
  static Value array();
  static Value object();

  bool is_object() const { return kind == Kind::object; }
  bool is_array() const { return kind == Kind::array; }
  bool is_string() const { return kind == Kind::string; }
  bool is_integer() const { return kind == Kind::integer; }

  const Value* find(std::string_view key) const;
  // Object builder helpers (no duplicate check; callers use distinct keys).
  Value& set(std::string key, Value v);
  Value& push(Value v);
};

struct Member {
  std::string key;
  Value value;
};

inline Value Value::null() { return Value{}; }
inline Value Value::boolean_(bool v) { Value x; x.kind = Kind::boolean; x.b = v; return x; }
inline Value Value::integer(std::int64_t v) { Value x; x.kind = Kind::integer; x.i = v; return x; }
inline Value Value::string(std::string v) { Value x; x.kind = Kind::string; x.s = std::move(v); return x; }
inline Value Value::array() { Value x; x.kind = Kind::array; return x; }
inline Value Value::object() { Value x; x.kind = Kind::object; return x; }
inline Value& Value::push(Value v) { arr.push_back(std::move(v)); return arr.back(); }

enum class ParseError : std::uint8_t { none, json, depth, duplicate_key };

inline constexpr int kMaxDepth = 16;

// Parses exactly one JSON value surrounded by optional whitespace. The first failure wins.
ParseError parse(std::string_view text, Value& out);

// Appends the canonical form of v. Returns false if v contains a non-integer number.
bool write_canonical(const Value& v, std::string& out);
void write_string(std::string_view s, std::string& out);

// UTF-16 code unit order of two UTF-8 strings (RFC 8785 key order).
bool utf16_less(std::string_view a, std::string_view b);

}  // namespace sw::json
