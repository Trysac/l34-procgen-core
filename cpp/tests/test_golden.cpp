#include <catch2/catch_test_macros.hpp>
#include <filesystem>
#include <string>

#include "test_helpers.hpp"

TEST_CASE("golden fixtures (spec/fixtures/golden.jsonl)", "[golden]") {
  const std::string path = std::string(SEEDWORKS_SPEC_DIR) + "/fixtures/golden.jsonl";
  if (!std::filesystem::exists(path)) SKIP("no golden.jsonl yet");
  std::string text = swt::read_file(path);
  int total = 0, passed = 0;
  std::size_t pos = 0;
  while (pos < text.size()) {
    std::size_t nl = text.find('\n', pos);
    if (nl == std::string::npos) nl = text.size();
    std::string line = text.substr(pos, nl - pos);
    pos = nl + 1;
    if (!line.empty() && line.back() == '\r') line.pop_back();
    if (line.empty()) continue;
    ++total;
    swt::Value v;
    REQUIRE(sw::json::parse(line, v) == sw::json::ParseError::none);
    std::string req;
    REQUIRE(sw::json::write_canonical(*v.find("request"), req));
    auto r = sw::generate(req);
    INFO(v.find("id")->s);
    CHECK(sw::sha256_hex(r.json) == v.find("hash")->s);
    if (const auto* st = v.find("status")) CHECK(sw::status_name(r.status) == st->s);
    if (sw::sha256_hex(r.json) == v.find("hash")->s) ++passed;
  }
  CHECK(total > 0);
  CHECK(passed == total);
}
