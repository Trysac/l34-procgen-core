#include <set>
#include "json.hpp"

#include <algorithm>
#include <charconv>

namespace sw::json {

const Value* Value::find(std::string_view key) const {
  for (const auto& m : obj)
    if (m.key == key) return &m.value;
  return nullptr;
}

Value& Value::set(std::string key, Value v) {
  obj.push_back(Member{std::move(key), std::move(v)});
  return obj.back().value;
}

namespace {

class Parser {
 public:
  explicit Parser(std::string_view t) : p_(t.data()), end_(t.data() + t.size()) {}

  ParseError run(Value& out) {
    ws();
    if (!value(out, 0)) return err_;
    ws();
    if (p_ != end_) return ParseError::json;
    return ParseError::none;
  }

 private:
  const char* p_;
  const char* end_;
  ParseError err_ = ParseError::json;

  bool fail(ParseError e) {
    err_ = e;
    return false;
  }
  void ws() {
    while (p_ != end_ && (*p_ == ' ' || *p_ == '\t' || *p_ == '\n' || *p_ == '\r')) ++p_;
  }
  bool lit(std::string_view w) {
    if (static_cast<std::size_t>(end_ - p_) < w.size()) return false;
    if (std::string_view(p_, w.size()) != w) return false;
    p_ += w.size();
    return true;
  }

  bool value(Value& out, int depth) {
    if (p_ == end_) return fail(ParseError::json);
    switch (*p_) {
      case '{': return object(out, depth + 1);
      case '[': return array(out, depth + 1);
      case '"': out.kind = Value::Kind::string; return string(out.s);
      case 't': if (!lit("true")) return fail(ParseError::json); out = Value::boolean_(true); return true;
      case 'f': if (!lit("false")) return fail(ParseError::json); out = Value::boolean_(false); return true;
      case 'n': if (!lit("null")) return fail(ParseError::json); out = Value::null(); return true;
      default: return number(out);
    }
  }

  bool object(Value& out, int depth) {
    if (depth > kMaxDepth) return fail(ParseError::depth);
    ++p_;
    out = Value::object();
    std::set<std::string> seen;
    ws();
    if (p_ != end_ && *p_ == '}') { ++p_; return true; }
    for (;;) {
      ws();
      if (p_ == end_ || *p_ != '"') return fail(ParseError::json);
      std::string key;
      if (!string(key)) return false;
      // O(log n) duplicate check (a linear find made 40k-key objects quadratic).
      if (!seen.insert(key).second) return fail(ParseError::duplicate_key);
      ws();
      if (p_ == end_ || *p_ != ':') return fail(ParseError::json);
      ++p_;
      ws();
      Value v;
      if (!value(v, depth)) return false;
      out.obj.push_back(Member{std::move(key), std::move(v)});
      ws();
      if (p_ == end_) return fail(ParseError::json);
      if (*p_ == ',') { ++p_; continue; }
      if (*p_ == '}') { ++p_; return true; }
      return fail(ParseError::json);
    }
  }

  bool array(Value& out, int depth) {
    if (depth > kMaxDepth) return fail(ParseError::depth);
    ++p_;
    out = Value::array();
    ws();
    if (p_ != end_ && *p_ == ']') { ++p_; return true; }
    for (;;) {
      ws();
      Value v;
      if (!value(v, depth)) return false;
      out.arr.push_back(std::move(v));
      ws();
      if (p_ == end_) return fail(ParseError::json);
      if (*p_ == ',') { ++p_; continue; }
      if (*p_ == ']') { ++p_; return true; }
      return fail(ParseError::json);
    }
  }

  static int hexval(char c) {
    if (c >= '0' && c <= '9') return c - '0';
    if (c >= 'a' && c <= 'f') return c - 'a' + 10;
    if (c >= 'A' && c <= 'F') return c - 'A' + 10;
    return -1;
  }
  bool hex4(std::uint32_t& v) {
    if (end_ - p_ < 4) return false;
    v = 0;
    for (int k = 0; k < 4; ++k) {
      int h = hexval(p_[k]);
      if (h < 0) return false;
      v = (v << 4) | static_cast<std::uint32_t>(h);
    }
    p_ += 4;
    return true;
  }
  static void put_utf8(std::uint32_t cp, std::string& s) {
    if (cp < 0x80) {
      s.push_back(static_cast<char>(cp));
    } else if (cp < 0x800) {
      s.push_back(static_cast<char>(0xC0 | (cp >> 6)));
      s.push_back(static_cast<char>(0x80 | (cp & 0x3F)));
    } else if (cp < 0x10000) {
      s.push_back(static_cast<char>(0xE0 | (cp >> 12)));
      s.push_back(static_cast<char>(0x80 | ((cp >> 6) & 0x3F)));
      s.push_back(static_cast<char>(0x80 | (cp & 0x3F)));
    } else {
      s.push_back(static_cast<char>(0xF0 | (cp >> 18)));
      s.push_back(static_cast<char>(0x80 | ((cp >> 12) & 0x3F)));
      s.push_back(static_cast<char>(0x80 | ((cp >> 6) & 0x3F)));
      s.push_back(static_cast<char>(0x80 | (cp & 0x3F)));
    }
  }

  // Validates one UTF-8 sequence starting at p_ (first byte >= 0x80) and appends it.
  bool utf8(std::string& s) {
    auto b0 = static_cast<unsigned char>(*p_);
    int n;
    std::uint32_t cp;
    if (b0 >= 0xC2 && b0 <= 0xDF) { n = 1; cp = b0 & 0x1F; }
    else if (b0 >= 0xE0 && b0 <= 0xEF) { n = 2; cp = b0 & 0x0F; }
    else if (b0 >= 0xF0 && b0 <= 0xF4) { n = 3; cp = b0 & 0x07; }
    else return false;
    if (end_ - p_ < n + 1) return false;
    for (int k = 1; k <= n; ++k) {
      auto b = static_cast<unsigned char>(p_[k]);
      if ((b & 0xC0) != 0x80) return false;
      cp = (cp << 6) | (b & 0x3F);
    }
    if (n == 2 && (cp < 0x800 || (cp >= 0xD800 && cp <= 0xDFFF))) return false;
    if (n == 3 && (cp < 0x10000 || cp > 0x10FFFF)) return false;
    s.append(p_, static_cast<std::size_t>(n + 1));
    p_ += n + 1;
    return true;
  }

  bool string(std::string& s) {
    ++p_;  // opening quote
    for (;;) {
      if (p_ == end_) return fail(ParseError::json);
      auto c = static_cast<unsigned char>(*p_);
      if (c == '"') { ++p_; return true; }
      if (c < 0x20) return fail(ParseError::json);
      if (c == '\\') {
        ++p_;
        if (p_ == end_) return fail(ParseError::json);
        char e = *p_++;
        switch (e) {
          case '"': s.push_back('"'); break;
          case '\\': s.push_back('\\'); break;
          case '/': s.push_back('/'); break;
          case 'b': s.push_back('\b'); break;
          case 'f': s.push_back('\f'); break;
          case 'n': s.push_back('\n'); break;
          case 'r': s.push_back('\r'); break;
          case 't': s.push_back('\t'); break;
          case 'u': {
            std::uint32_t u;
            if (!hex4(u)) return fail(ParseError::json);
            if (u >= 0xDC00 && u <= 0xDFFF) return fail(ParseError::json);
            if (u >= 0xD800 && u <= 0xDBFF) {
              if (end_ - p_ < 2 || p_[0] != '\\' || p_[1] != 'u') return fail(ParseError::json);
              p_ += 2;
              std::uint32_t lo;
              if (!hex4(lo) || lo < 0xDC00 || lo > 0xDFFF) return fail(ParseError::json);
              u = 0x10000 + ((u - 0xD800) << 10) + (lo - 0xDC00);
            }
            put_utf8(u, s);
            break;
          }
          default: return fail(ParseError::json);
        }
        continue;
      }
      if (c < 0x80) { s.push_back(static_cast<char>(c)); ++p_; continue; }
      if (!utf8(s)) return fail(ParseError::json);
    }
  }

  bool number(Value& out) {
    const char* start = p_;
    bool integral = true;
    if (p_ != end_ && *p_ == '-') ++p_;
    if (p_ == end_) return fail(ParseError::json);
    if (*p_ == '0') {
      ++p_;
    } else if (*p_ >= '1' && *p_ <= '9') {
      while (p_ != end_ && *p_ >= '0' && *p_ <= '9') ++p_;
    } else {
      return fail(ParseError::json);
    }
    if (p_ != end_ && *p_ == '.') {
      integral = false;
      ++p_;
      if (p_ == end_ || *p_ < '0' || *p_ > '9') return fail(ParseError::json);
      while (p_ != end_ && *p_ >= '0' && *p_ <= '9') ++p_;
    }
    if (p_ != end_ && (*p_ == 'e' || *p_ == 'E')) {
      integral = false;
      ++p_;
      if (p_ != end_ && (*p_ == '+' || *p_ == '-')) ++p_;
      if (p_ == end_ || *p_ < '0' || *p_ > '9') return fail(ParseError::json);
      while (p_ != end_ && *p_ >= '0' && *p_ <= '9') ++p_;
    }
    if (integral) {
      std::int64_t v = 0;
      auto r = std::from_chars(start, p_, v);
      if (r.ec == std::errc() && r.ptr == p_) {
        out = Value::integer(v);
        return true;
      }
    }
    out = Value{};
    out.kind = Value::Kind::number;
    out.s.assign(start, p_);
    return true;
  }
};

// Decodes the next code point of valid UTF-8 (input produced by the parser or the library).
std::uint32_t next_cp(std::string_view s, std::size_t& i) {
  auto b0 = static_cast<unsigned char>(s[i]);
  if (b0 < 0x80) { ++i; return b0; }
  int n = b0 >= 0xF0 ? 3 : b0 >= 0xE0 ? 2 : 1;
  std::uint32_t cp = b0 & (n == 3 ? 0x07 : n == 2 ? 0x0F : 0x1F);
  for (int k = 1; k <= n && i + static_cast<std::size_t>(k) < s.size(); ++k)
    cp = (cp << 6) | (static_cast<unsigned char>(s[i + static_cast<std::size_t>(k)]) & 0x3F);
  i += static_cast<std::size_t>(n + 1);
  return cp;
}

}  // namespace

ParseError parse(std::string_view text, Value& out) {
  Parser p(text);
  return p.run(out);
}

bool utf16_less(std::string_view a, std::string_view b) {
  std::size_t i = 0, j = 0;
  std::uint16_t pa[2], pb[2];
  int na = 0, nb = 0, ka = 0, kb = 0;
  for (;;) {
    if (ka == na) {
      if (i >= a.size()) { na = 0; } else {
        std::uint32_t c = next_cp(a, i);
        if (c >= 0x10000) { c -= 0x10000; pa[0] = static_cast<std::uint16_t>(0xD800 + (c >> 10)); pa[1] = static_cast<std::uint16_t>(0xDC00 + (c & 0x3FF)); na = 2; }
        else { pa[0] = static_cast<std::uint16_t>(c); na = 1; }
      }
      ka = 0;
    }
    if (kb == nb) {
      if (j >= b.size()) { nb = 0; } else {
        std::uint32_t c = next_cp(b, j);
        if (c >= 0x10000) { c -= 0x10000; pb[0] = static_cast<std::uint16_t>(0xD800 + (c >> 10)); pb[1] = static_cast<std::uint16_t>(0xDC00 + (c & 0x3FF)); nb = 2; }
        else { pb[0] = static_cast<std::uint16_t>(c); nb = 1; }
      }
      kb = 0;
    }
    if (na == 0 || nb == 0) return na == 0 && nb != 0;
    if (pa[ka] != pb[kb]) return pa[ka] < pb[kb];
    ++ka;
    ++kb;
  }
}

void write_string(std::string_view s, std::string& out) {
  static constexpr char hex[] = "0123456789abcdef";
  out.push_back('"');
  for (char ch : s) {
    auto c = static_cast<unsigned char>(ch);
    switch (c) {
      case '"': out += "\\\""; break;
      case '\\': out += "\\\\"; break;
      case '\b': out += "\\b"; break;
      case '\t': out += "\\t"; break;
      case '\n': out += "\\n"; break;
      case '\f': out += "\\f"; break;
      case '\r': out += "\\r"; break;
      default:
        if (c < 0x20) {
          out += "\\u00";
          out.push_back(hex[c >> 4]);
          out.push_back(hex[c & 15]);
        } else {
          out.push_back(ch);
        }
    }
  }
  out.push_back('"');
}

bool write_canonical(const Value& v, std::string& out) {
  switch (v.kind) {
    case Value::Kind::null_: out += "null"; return true;
    case Value::Kind::boolean: out += v.b ? "true" : "false"; return true;
    case Value::Kind::integer: {
      char buf[24];
      auto r = std::to_chars(buf, buf + sizeof buf, v.i);
      out.append(buf, r.ptr);
      return true;
    }
    case Value::Kind::number: return false;
    case Value::Kind::string: write_string(v.s, out); return true;
    case Value::Kind::array: {
      out.push_back('[');
      bool first = true;
      for (const auto& e : v.arr) {
        if (!first) out.push_back(',');
        first = false;
        if (!write_canonical(e, out)) return false;
      }
      out.push_back(']');
      return true;
    }
    case Value::Kind::object: {
      std::vector<const Member*> ms;
      ms.reserve(v.obj.size());
      for (const auto& m : v.obj) ms.push_back(&m);
      std::sort(ms.begin(), ms.end(),
                [](const Member* x, const Member* y) { return utf16_less(x->key, y->key); });
      out.push_back('{');
      bool first = true;
      for (const auto* m : ms) {
        if (!first) out.push_back(',');
        first = false;
        write_string(m->key, out);
        out.push_back(':');
        if (!write_canonical(m->value, out)) return false;
      }
      out.push_back('}');
      return true;
    }
  }
  return false;
}

}  // namespace sw::json
