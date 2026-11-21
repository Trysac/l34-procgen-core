// C ABI (the WASM boundary) and regressions found by the independent reviews.
#include <catch2/catch_test_macros.hpp>
#include <cstring>
#include <string>
#include "seedworks/capi.h"
#include "seedworks/seedworks.hpp"

namespace {
std::string take(const char* p) {
  REQUIRE(p != nullptr);
  std::string s(p);
  sw_free(p);
  return s;
}
std::string gen(const std::string& req) { return sw::generate(req).json; }
}  // namespace

TEST_CASE("C ABI round trip, null and invalid inputs") {
  const std::string req = R"({"schema":"procgen-request.v1","generator":"maze.wilson","seed":"42","params":{"w":11,"h":11}})";
  void* buf = sw_alloc(req.size() + 1);
  REQUIRE(buf != nullptr);
  std::memcpy(buf, req.data(), req.size());
  std::string out = take(sw_generate(static_cast<const char*>(buf), req.size()));
  sw_dealloc(buf, req.size() + 1);
  CHECK(out == sw::generate(req).json);
  CHECK(take(sw_hash(out.data(), out.size())) == sw::sha256_hex(out));
  CHECK(take(sw_generate(nullptr, 5)).find("\"invalid_params\"") != std::string::npos);
  CHECK(take(sw_hash("not json", 8)).empty());
  CHECK(take(sw_hash("[1.5]", 5)).empty());
  CHECK(take(sw_hash(nullptr, 0)).empty());
}

TEST_CASE("errors are sorted by UTF-8 bytes (review CR-1)") {
  std::string r = gen(R"({"schema":"procgen-request.v1","generator":"maze.prim","seed":"1","params":{"😀":1,"！":1}})");
  CHECK(r.find("\"！\"") < r.find("\"😀\""));
}

TEST_CASE("one code per parameter: type wins (review CR-2)") {
  std::string r = gen(R"({"schema":"procgen-request.v1","generator":"maze.growing_tree","seed":"1","params":{"mix":{"newest":200,"foo":1}}})");
  CHECK(r.find(R"({"code":"type","param":"mix"})") != std::string::npos);
  CHECK(r.find(R"("range")") == std::string::npos);
}

TEST_CASE("algo_version 1 accepted and not echoed, others invalid") {
  std::string a = gen(R"({"schema":"procgen-request.v1","generator":"maze.prim","seed":"3","params":{"w":7,"h":7}})");
  std::string b = gen(R"({"schema":"procgen-request.v1","generator":"maze.prim","seed":"3","algo_version":"1","params":{"w":7,"h":7}})");
  CHECK(a == b);
  CHECK(gen(R"({"schema":"procgen-request.v1","generator":"maze.prim","seed":"3","algo_version":"2"})").find(R"({"code":"invalid","param":"algo_version"})") != std::string::npos);
}

TEST_CASE("max_backtracks capped at 10000 (security review SR-1)") {
  CHECK(gen(R"({"schema":"procgen-request.v1","generator":"wfc.tiled","seed":"1","params":{"max_backtracks":10001}})").find(R"({"code":"range","param":"max_backtracks"})") != std::string::npos);
}

TEST_CASE("many-key objects parse in linear-ish time (review CR-5)") {
  std::string big = "{";
  for (int i = 0; i < 40000; ++i) big += (i ? ",\"k" : "\"k") + std::to_string(i) + "\":1";
  big += "}";
  CHECK(sw::hash_canonical(big).size() == 64);
}

TEST_CASE("limit sizes finish") {
  for (const char* r : {
           R"({"schema":"procgen-request.v1","generator":"maze.wilson","seed":"1","params":{"w":1025,"h":1025}})",
           R"({"schema":"procgen-request.v1","generator":"terrain.fbm","seed":"1","params":{"w":1025,"h":1025,"octaves":8}})",
           R"({"schema":"procgen-request.v1","generator":"dungeon.bsp","seed":"1","params":{"w":513,"h":513,"max_depth":10}})",
           R"({"schema":"procgen-request.v1","generator":"wfc.tiled","seed":"1","params":{"w":128,"h":128}})"}) {
    CHECK(sw::generate(r).status != sw::Status::invalid_params);
  }
}
