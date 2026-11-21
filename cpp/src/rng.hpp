// Random streams of spec section 1. All arithmetic is unsigned and wraps.
#pragma once

#include <cstdint>
#include <span>
#include <string_view>
#include <utility>

namespace sw {

constexpr std::uint64_t fnv1a64(std::string_view bytes) {
  std::uint64_t h = 0xcbf29ce484222325ULL;
  for (char c : bytes) {
    h ^= static_cast<unsigned char>(c);
    h *= 0x100000001b3ULL;
  }
  return h;
}

constexpr std::uint64_t splitmix64_next(std::uint64_t& state) {
  state += 0x9E3779B97F4A7C15ULL;
  std::uint64_t z = state;
  z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9ULL;
  z = (z ^ (z >> 27)) * 0x94D049BB133111EBULL;
  return z ^ (z >> 31);
}

class Pcg32 {
 public:
  constexpr Pcg32() = default;
  constexpr Pcg32(std::uint64_t initstate, std::uint64_t initseq) { seed(initstate, initseq); }

  constexpr void seed(std::uint64_t initstate, std::uint64_t initseq) {
    state_ = 0;
    inc_ = (initseq << 1) | 1u;
    step();
    state_ += initstate;
    step();
  }

  constexpr std::uint32_t next_u32() {
    std::uint64_t old = state_;
    step();
    auto xorshifted = static_cast<std::uint32_t>(((old >> 18) ^ old) >> 27);
    auto rot = static_cast<std::uint32_t>(old >> 59);
    return (xorshifted >> rot) | (xorshifted << ((32u - rot) & 31u));
  }

  // Lemire's nearly divisionless bounded draw with rejection; 1 <= n <= 2^32-1.
  constexpr std::uint32_t bounded(std::uint32_t n) {
    std::uint32_t x = next_u32();
    std::uint64_t m = static_cast<std::uint64_t>(x) * n;
    auto l = static_cast<std::uint32_t>(m);
    if (l < n) {
      std::uint32_t t = (0u - n) % n;
      while (l < t) {
        x = next_u32();
        m = static_cast<std::uint64_t>(x) * n;
        l = static_cast<std::uint32_t>(m);
      }
    }
    return static_cast<std::uint32_t>(m >> 32);
  }

  // Inclusive range, requires lo <= hi.
  constexpr std::int64_t range(std::int64_t lo, std::int64_t hi) {
    return lo + static_cast<std::int64_t>(bounded(static_cast<std::uint32_t>(hi - lo + 1)));
  }
  constexpr bool chance(std::uint32_t pct) { return bounded(100) < pct; }

  template <class T>
  constexpr void shuffle(std::span<T> a) {
    if (a.size() <= 1) return;
    for (std::size_t i = a.size() - 1; i >= 1; --i) {
      std::size_t j = bounded(static_cast<std::uint32_t>(i + 1));
      std::swap(a[i], a[j]);
    }
  }

  // ws all >= 1. Returns the smallest i with cum[i] > r.
  template <class W>
  constexpr std::size_t weighted(std::span<const W> ws) {
    std::uint64_t total = 0;
    for (auto w : ws) total += static_cast<std::uint64_t>(w);
    std::uint64_t r = bounded(static_cast<std::uint32_t>(total));
    std::uint64_t cum = 0;
    for (std::size_t i = 0; i < ws.size(); ++i) {
      cum += static_cast<std::uint64_t>(ws[i]);
      if (cum > r) return i;
    }
    return ws.size() - 1;
  }

  constexpr std::uint64_t state() const { return state_; }
  constexpr std::uint64_t inc() const { return inc_; }

 private:
  constexpr void step() { state_ = state_ * 6364136223846793005ULL + inc_; }
  std::uint64_t state_ = 0;
  std::uint64_t inc_ = 1;
};

// Stream of a generator (spec 1.4).
constexpr Pcg32 make_stream(std::uint64_t seed, std::string_view generator_id) {
  std::uint64_t s = seed ^ fnv1a64(generator_id);
  std::uint64_t a = splitmix64_next(s);
  std::uint64_t b = splitmix64_next(s);
  return Pcg32(a, b);
}

}  // namespace sw
