#include <catch2/catch_test_macros.hpp>
#include <string>

#include "json.hpp"
#include "seedworks/seedworks.hpp"
#include "test_helpers.hpp"

using sw::json::ParseError;
using sw::json::Value;

namespace {
ParseError P(std::string_view s) {
  Value v;
  return sw::json::parse(s, v);
}
std::string canon(std::string_view s) {
  std::string out;
  REQUIRE(sw::canonicalize(s, out));
  return out;
}
std::string nest(int n) {  // n nested arrays
  return std::string(static_cast<std::size_t>(n), '[') + std::string(static_cast<std::size_t>(n), ']');
}
}  // namespace

TEST_CASE("strict parser accepts RFC 8259 documents", "[json]") {
  for (const char* s : {"{}", "[]", "0", "-0", "1.5e-3", "\"\"", "true", "false", "null", " \t\r\n{ \"a\" : [ 1 , 2 ] } ",
                        "\"\\\" \\\\ \\/ \\b \\f \\n \\r \\t \\u00e9 \\ud83d\\ude00\"",
                        "\"\xc3\xa9\xe2\x82\xac\xf0\x9f\x98\x80\""})
    CHECK(P(s) == ParseError::none);
  CHECK(P(nest(16)) == ParseError::none);
}

TEST_CASE("strict parser rejects with the right first error", "[json]") {
  for (const char* s : {"", " ", "{", "[1,]", "{\"a\":1,}", "01", "1.", ".5", "1e", "+1", "tru", "nul", "'a'",
                        "\"\\x\"", "\"\\u12\"", "\"\\ud800\"", "\"\\udc00\"", "\"\\ud800\\u0041\"", "\"\x01\"",
                        "\"\xc0\xaf\"", "\"\xed\xa0\x80\"", "\"\xf5\x80\x80\x80\"", "\"\x80\"", "\"\xe2\x82\"",
                        "\xef\xbb\xbf{}", "/**/{}", "{} x", "{}{}", "[1 2]", "{\"a\" 1}", "{1:2}", "NaN", "\"abc"})
    CHECK(P(s) == ParseError::json);
  CHECK(P(nest(17)) == ParseError::depth);
  CHECK(P("{\"a\":" + nest(16) + "}") == ParseError::depth);  // the object counts as depth 1
  CHECK(P("{\"a\":1,\"a\":2}") == ParseError::duplicate_key);
  CHECK(P("{\"a\":1,\"\\u0061\":2}") == ParseError::duplicate_key);
  // First failure wins, in text order.
  CHECK(P("{\"a\":1,\"a\":" + nest(20) + "}") == ParseError::duplicate_key);
  CHECK(P("{\"b\":" + nest(20) + ",\"b\":1}") == ParseError::depth);
  CHECK(P("{\"a\":tru," + nest(20) + "}") == ParseError::json);
  CHECK(P("{\"a\":1,\"a\"") == ParseError::duplicate_key);  // checked before ':'
}

TEST_CASE("integers vs non-integers", "[json]") {
  Value v;
  REQUIRE(sw::json::parse("[9223372036854775807,-9223372036854775808,9223372036854775808,1.0,1e2,-0]", v) ==
          ParseError::none);
  CHECK(v.arr[0].is_integer());
  CHECK(v.arr[1].is_integer());
  CHECK_FALSE(v.arr[2].is_integer());
  CHECK_FALSE(v.arr[3].is_integer());
  CHECK_FALSE(v.arr[4].is_integer());
  CHECK(v.arr[5].is_integer());
  CHECK(v.arr[5].i == 0);
}

TEST_CASE("canonical writer (RFC 8785 subset)", "[json]") {
  CHECK(canon(" { \"b\" : 1, \"a\" : [ true, null, -0, \"x\" ] } ") == R"({"a":[true,null,0,"x"],"b":1})");
  CHECK(canon(R"("\u0000\u001f\b\t\n\f\r\"\\\/\u007f\u00e9")") ==
        "\"\\u0000\\u001f\\b\\t\\n\\f\\r\\\"\\\\/\x7f\xc3\xa9\"");
  // Keys sorted by UTF-16 code units: U+FF61 (unit 0xFF61) sorts after U+1F600 (0xD83D 0xDE00).
  CHECK(canon(R"({"\uff61":1,"\ud83d\ude00":2,"z":3})") == "{\"z\":3,\"\xf0\x9f\x98\x80\":2,\"\xef\xbd\xa1\":1}");
  std::string out;
  CHECK_FALSE(sw::canonicalize("[1.5]", out));
  CHECK_FALSE(sw::canonicalize("{\"a\":1e3}", out));
  CHECK(sw::hash_canonical("[1.5]").empty());
  CHECK(sw::hash_canonical("{").empty());
  CHECK(sw::hash_canonical("{ }") == sw::sha256_hex("{}"));
}

TEST_CASE("request envelope errors (spec 2)", "[json][request]") {
  auto errs = [](const std::string& req) {
    auto r = sw::generate(req);
    REQUIRE(r.status == sw::Status::invalid_params);
    Value v;
    REQUIRE(sw::json::parse(r.json, v) == ParseError::none);
    std::string s;
    for (const auto& e : v.find("errors")->arr) s += e.find("param")->s + "/" + e.find("code")->s + " ";
    return s;
  };
  CHECK(errs("{") == "$/json ");
  CHECK(errs(nest(17)) == "$/depth ");
  CHECK(errs("[]") == "$/type ");
  CHECK(errs(std::string(65537, ' ')) == "$/too_large ");
  CHECK(errs("{}") == "generator/unknown schema/invalid seed/invalid ");
  CHECK(errs(R"({"schema":"procgen-request.v1","generator":"maze.wilson","seed":"01","x":1,"params":{"w":6,"q":1}})") ==
        "q/unknown seed/invalid w/odd x/unknown ");
  CHECK(errs(swt::request("maze.wilson", 1, R"({"w":"11","h":1027,"braid":-1})")) == "braid/range h/range w/type ");
  for (const char* seed : {"\"-1\"", "\"18446744073709551616\"", "\"\"", "\"1a\"", "7"})
    CHECK(errs(std::string(R"({"schema":"procgen-request.v1","generator":"maze.wilson","seed":)") + seed + "}") ==
          "seed/invalid ");
  auto ok = sw::generate(R"({"schema":"procgen-request.v1","generator":"maze.wilson","seed":"18446744073709551615"})");
  CHECK(ok.status == sw::Status::ok);
}
