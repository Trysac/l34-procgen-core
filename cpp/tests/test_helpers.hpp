#pragma once

#include <catch2/catch_test_macros.hpp>
#include <cstdint>
#include <fstream>
#include <iterator>
#include <string>
#include <vector>

#include "encode.hpp"
#include "json.hpp"
#include "seedworks/seedworks.hpp"

namespace swt {

using sw::json::Value;

inline std::string request(const std::string& gen, std::uint64_t seed, const std::string& params = "{}") {
  return R"({"schema":"procgen-request.v1","generator":")" + gen + R"(","seed":")" + std::to_string(seed) +
         R"(","params":)" + params + "}";
}

struct Doc {
  sw::Status status;
  std::string text;
  Value v;
  const Value& at(std::string_view k) const { return *v.find(k); }
  std::int64_t stat(std::string_view k) const { return at("stats").find(k)->i; }
  std::int64_t param(std::string_view k) const { return at("params").find(k)->i; }
  std::vector<std::uint32_t> layer(std::string_view name = "tiles") const {
    const Value* l = at("grid").find("layers")->find(name);
    std::vector<std::uint32_t> out;
    REQUIRE(sw::rle_decode(l->find("encoding")->s, l->find("data")->s, out));
    return out;
  }
  int w() const { return static_cast<int>(at("grid").find("w")->i); }
  int h() const { return static_cast<int>(at("grid").find("h")->i); }
};

inline Doc run(const std::string& gen, std::uint64_t seed, const std::string& params = "{}") {
  auto r = sw::generate(request(gen, seed, params));
  Doc d{r.status, r.json, {}};
  REQUIRE(sw::json::parse(r.json, d.v) == sw::json::ParseError::none);
  return d;
}

inline std::string read_file(const std::string& p) {
  std::ifstream f(p, std::ios::binary);
  return std::string(std::istreambuf_iterator<char>(f), std::istreambuf_iterator<char>());
}

// Number of cells reachable from `start` through cells for which pred(value) holds (4-neighbourhood).
template <class Pred>
int flood(const std::vector<std::uint32_t>& g, int w, int h, int start, Pred pred) {
  std::vector<char> seen(g.size(), 0);
  std::vector<int> q{start};
  seen[static_cast<std::size_t>(start)] = 1;
  for (std::size_t i = 0; i < q.size(); ++i) {
    int c = q[i], x = c % w, y = c / w;
    const int nx[4] = {x, x + 1, x, x - 1}, ny[4] = {y - 1, y, y + 1, y};
    for (int d = 0; d < 4; ++d) {
      if (nx[d] < 0 || ny[d] < 0 || nx[d] >= w || ny[d] >= h) continue;
      int n = ny[d] * w + nx[d];
      if (!seen[static_cast<std::size_t>(n)] && pred(g[static_cast<std::size_t>(n)])) {
        seen[static_cast<std::size_t>(n)] = 1;
        q.push_back(n);
      }
    }
  }
  return static_cast<int>(q.size());
}

}  // namespace swt
