#include <array>
#include <catch2/catch_test_macros.hpp>
#include <numeric>
#include <vector>

#include "rng.hpp"

using sw::Pcg32;

TEST_CASE("FNV-1a 64 vectors", "[rng]") {
  STATIC_REQUIRE(sw::fnv1a64("") == 0xcbf29ce484222325ULL);
  STATIC_REQUIRE(sw::fnv1a64("a") == 0xaf63dc4c8601ec8cULL);
  STATIC_REQUIRE(sw::fnv1a64("foobar") == 0x85944171f73967e8ULL);
}

TEST_CASE("SplitMix64 vectors", "[rng]") {
  std::uint64_t s = 0;
  REQUIRE(sw::splitmix64_next(s) == 0xe220a8397b1dcdafULL);
  REQUIRE(sw::splitmix64_next(s) == 0x6e789e6aa1b965f4ULL);
  REQUIRE(sw::splitmix64_next(s) == 0x06c45d188009454fULL);
}

TEST_CASE("PCG32 matches O'Neill's pcg32-demo (initstate 42, initseq 54)", "[rng]") {
  Pcg32 p(42, 54);
  const std::array<std::uint32_t, 6> expected = {0xa15c02b7, 0x7b47f409, 0xba1d3330,
                                                 0x83d2f293, 0xbfa4784b, 0xcbed606e};
  for (auto e : expected) REQUIRE(p.next_u32() == e);
}

namespace {
// Independent reference for spec 1.5 bounded().
std::uint32_t ref_bounded(Pcg32& p, std::uint32_t n) {
  for (;;) {
    std::uint64_t m = std::uint64_t{p.next_u32()} * n;
    auto l = static_cast<std::uint32_t>(m);
    auto t = static_cast<std::uint32_t>((std::uint64_t{1} << 32) % n);
    if (l >= t) return static_cast<std::uint32_t>(m >> 32);
  }
}
}  // namespace

TEST_CASE("Lemire bounded draw: same values and same consumption as a reference", "[rng]") {
  for (std::uint32_t n : {1u, 2u, 3u, 7u, 100u, 1000u, 65537u, 0x7FFFFFFFu, 0x80000001u, 0xFFFFFFFFu}) {
    Pcg32 a(123, 456), b(123, 456);
    for (int i = 0; i < 2000; ++i) {
      auto x = a.bounded(n);
      REQUIRE(x < n);
      REQUIRE(x == ref_bounded(b, n));
    }
    REQUIRE(a.state() == b.state());
  }
}

TEST_CASE("bounded(1) still consumes one draw; shuffle of length <= 1 consumes nothing", "[rng]") {
  Pcg32 a(1, 2), b(1, 2);
  REQUIRE(a.bounded(1) == 0);
  b.next_u32();
  REQUIRE(a.state() == b.state());
  std::vector<int> one{5};
  a.shuffle(std::span<int>(one));
  std::vector<int> none;
  a.shuffle(std::span<int>(none));
  REQUIRE(a.state() == b.state());
}

TEST_CASE("range, chance, shuffle and weighted follow spec 1.5", "[rng]") {
  Pcg32 a(9, 9), b(9, 9);
  for (int i = 0; i < 100; ++i) REQUIRE(a.range(-3, 5) == -3 + static_cast<std::int64_t>(b.bounded(9)));
  for (int i = 0; i < 100; ++i) REQUIRE(a.chance(30) == (b.bounded(100) < 30));
  std::vector<int> v(10);
  std::iota(v.begin(), v.end(), 0);
  std::vector<int> w = v;
  a.shuffle(std::span<int>(v));
  for (std::size_t i = w.size() - 1; i >= 1; --i) std::swap(w[i], w[b.bounded(static_cast<std::uint32_t>(i + 1))]);
  REQUIRE(v == w);
  const std::uint32_t ws[] = {3, 1, 6};
  for (int i = 0; i < 200; ++i) {
    std::uint32_t r = b.bounded(10);
    std::size_t expect = r < 3 ? 0 : r < 4 ? 1 : 2;
    REQUIRE(a.weighted(std::span<const std::uint32_t>(ws)) == expect);
  }
}

TEST_CASE("stream of a generator (spec 1.4)", "[rng]") {
  std::uint64_t s = 42 ^ sw::fnv1a64("maze.wilson");
  std::uint64_t i0 = sw::splitmix64_next(s), i1 = sw::splitmix64_next(s);
  Pcg32 ref(i0, i1), got = sw::make_stream(42, "maze.wilson");
  for (int i = 0; i < 10; ++i) REQUIRE(got.next_u32() == ref.next_u32());
}
