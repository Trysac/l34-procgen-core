// cave.cellular (spec 5) and terrain.fbm (spec 6).
#include <algorithm>

#include "gen_common.hpp"

namespace sw::gen {

void run_cave(const Value& params, Pcg32& rng, Errors& errors, Output& out) {
  Params P(params, errors);
  const int w = static_cast<int>(P.integer("w", 64, 8, 1025));
  const int h = static_cast<int>(P.integer("h", 48, 8, 1025));
  const std::int64_t fill = P.integer("fill", 45, 0, 100);
  const std::int64_t steps = P.integer("steps", 4, 0, 16);
  const std::int64_t birth = P.integer("birth", 5, 0, 8);
  const std::int64_t survive = P.integer("survive", 4, 0, 8);
  const std::int64_t min_region = P.integer("min_region", 1, 0, 1050625);
  P.finish();
  if (errors.stop()) return;
  for (auto [k, v] : {std::pair{"w", std::int64_t{w}}, {"h", std::int64_t{h}}, {"fill", fill}, {"steps", steps},
                      {"birth", birth}, {"survive", survive}, {"min_region", min_region}})
    out.params.set(k, I(v));

  const std::size_t n = static_cast<std::size_t>(w) * static_cast<std::size_t>(h);
  std::vector<std::uint8_t> g(n), tmp(n);  // 0 wall, 1 floor
  std::vector<int> label(n);
  std::vector<int> queue;
  queue.reserve(n);
  int attempt = 0;
  std::int64_t largest = 0, removed = 0;
  auto interior = [&](int x, int y) { return x > 0 && y > 0 && x < w - 1 && y < h - 1; };
  for (attempt = 1; attempt <= 8; ++attempt) {
    for (int y = 0; y < h; ++y)
      for (int x = 0; x < w; ++x) {
        std::size_t i = static_cast<std::size_t>(y) * w + x;
        if (!interior(x, y)) g[i] = 0;
        else g[i] = rng.bounded(100) < static_cast<std::uint32_t>(fill) ? 0 : 1;
      }
    for (std::int64_t s = 0; s < steps; ++s) {
      for (int y = 0; y < h; ++y)
        for (int x = 0; x < w; ++x) {
          std::size_t i = static_cast<std::size_t>(y) * w + x;
          if (!interior(x, y)) { tmp[i] = 0; continue; }
          int walls = 0;
          for (int dy = -1; dy <= 1; ++dy)
            for (int dx = -1; dx <= 1; ++dx) {
              if (dx == 0 && dy == 0) continue;
              if (g[static_cast<std::size_t>(y + dy) * w + (x + dx)] == 0) ++walls;
            }
          if (g[i] == 0) tmp[i] = walls >= survive ? 0 : 1;
          else tmp[i] = walls >= birth ? 0 : 1;
        }
      std::swap(g, tmp);
    }
    std::fill(label.begin(), label.end(), -1);
    int regions = 0, best = -1;
    largest = 0;
    for (std::size_t i = 0; i < n; ++i) {
      if (g[i] != 1 || label[i] >= 0) continue;
      queue.clear();
      queue.push_back(static_cast<int>(i));
      label[i] = regions;
      for (std::size_t q = 0; q < queue.size(); ++q) {
        int c = queue[q];
        int cx = c % w, cy = c / w;
        const int nx[4] = {cx, cx + 1, cx, cx - 1}, ny[4] = {cy - 1, cy, cy + 1, cy};
        for (int d = 0; d < 4; ++d) {
          if (nx[d] < 0 || ny[d] < 0 || nx[d] >= w || ny[d] >= h) continue;
          std::size_t j = static_cast<std::size_t>(ny[d]) * w + nx[d];
          if (g[j] == 1 && label[j] < 0) {
            label[j] = regions;
            queue.push_back(static_cast<int>(j));
          }
        }
      }
      if (static_cast<std::int64_t>(queue.size()) > largest) {
        largest = static_cast<std::int64_t>(queue.size());
        best = regions;
      }
      ++regions;
    }
    for (std::size_t i = 0; i < n; ++i)
      if (g[i] == 1 && label[i] != best) g[i] = 0;
    removed = regions > 0 ? regions - 1 : 0;
    if (largest >= min_region || attempt == 8) break;
  }
  if (attempt > 8) attempt = 8;

  std::int64_t floor = 0;
  std::int64_t first = -1;
  for (std::size_t i = 0; i < n; ++i)
    if (g[i] == 1) {
      ++floor;
      if (first < 0) first = static_cast<std::int64_t>(i);
    }
  Value layers = Value::object();
  layers.set("tiles", make_layer_u8(g));
  out.grid = make_grid(w, h, legend({{"0", "wall"}, {"1", "floor"}}), std::move(layers));
  if (first >= 0) add_marker(out, "start", first % w, first / w);
  out.stats.set("floor", I(floor));
  out.stats.set("regions_removed", I(removed));
  out.stats.set("largest_region", I(largest));
  out.stats.set("attempts", I(attempt));
  out.stats.set("min_region_met", I(largest >= min_region ? 1 : 0));
}

namespace {

std::uint32_t lattice(std::int64_t ix, std::int64_t iy, std::uint32_t s) {
  std::uint32_t k = (static_cast<std::uint32_t>(ix) * 0x8DA6B343u) ^ (static_cast<std::uint32_t>(iy) * 0xD8163841u) ^
                    (s * 0xCB1AB31Fu);
  k ^= k >> 16;
  k *= 0x7FEB352Du;
  k ^= k >> 15;
  k *= 0x846CA68Bu;
  k ^= k >> 16;
  return k >> 16;
}

std::uint64_t fade(std::uint64_t t) { return (t * t * (196608 - 2 * t)) >> 32; }
std::uint64_t lerp(std::uint64_t a, std::uint64_t b, std::uint64_t s) { return (a * (65536 - s) + b * s) >> 16; }

constexpr std::int64_t kDefaultBands[5] = {16384, 24576, 32768, 45056, 53248};

}  // namespace

void run_terrain(const Value& params, Pcg32& rng, Errors& errors, Output& out) {
  Params P(params, errors);
  const int w = static_cast<int>(P.integer("w", 128, 2, 1025));
  const int h = static_cast<int>(P.integer("h", 128, 2, 1025));
  const int octaves = static_cast<int>(P.integer("octaves", 5, 1, 8));
  const std::int64_t scale = P.integer("scale", 32, 1, 1024);
  std::vector<std::int64_t> bands(kDefaultBands, kDefaultBands + 5);
  if (const Value* v = P.raw("bands")) {
    bool type_bad = !v->is_array();
    if (!type_bad)
      for (const auto& e : v->arr)
        if (!e.is_integer()) type_bad = true;
    if (type_bad) {
      P.error("bands", "type");
    } else {
      bool range_bad = v->arr.empty() || v->arr.size() > 15;
      for (const auto& e : v->arr)
        if (e.i < 0 || e.i > 65535) range_bad = true;
      if (range_bad) {
        P.error("bands", "range");
      } else {
        bool order_bad = false;
        for (std::size_t k = 1; k < v->arr.size(); ++k)
          if (v->arr[k].i <= v->arr[k - 1].i) order_bad = true;
        if (order_bad) P.error("bands", "order");
        else {
          bands.clear();
          for (const auto& e : v->arr) bands.push_back(e.i);
        }
      }
    }
  }
  P.finish();
  if (errors.stop()) return;
  out.params.set("w", I(w));
  out.params.set("h", I(h));
  out.params.set("octaves", I(octaves));
  out.params.set("scale", I(scale));
  Value bv = Value::array();
  for (auto b : bands) bv.push(I(b));
  out.params.set("bands", std::move(bv));

  std::uint32_t seeds[8];
  for (int o = 0; o < octaves; ++o) seeds[o] = rng.next_u32();
  const std::size_t n = static_cast<std::size_t>(w) * static_cast<std::size_t>(h);
  std::vector<std::uint16_t> height(n);
  std::vector<std::uint8_t> biome(n);
  const std::uint64_t denom = (std::uint64_t{1} << octaves) - 1;
  for (int y = 0; y < h; ++y)
    for (int x = 0; x < w; ++x) {
      std::uint64_t sum = 0;
      for (int o = 0; o < octaves; ++o) {
        std::int64_t cs = std::max<std::int64_t>(1, scale >> o);
        std::int64_t ix = x / cs, iy = y / cs;
        std::uint64_t sx = fade(static_cast<std::uint64_t>(((x - ix * cs) << 16) / cs));
        std::uint64_t sy = fade(static_cast<std::uint64_t>(((y - iy * cs) << 16) / cs));
        std::uint64_t top = lerp(lattice(ix, iy, seeds[o]), lattice(ix + 1, iy, seeds[o]), sx);
        std::uint64_t bot = lerp(lattice(ix, iy + 1, seeds[o]), lattice(ix + 1, iy + 1, seeds[o]), sx);
        sum += lerp(top, bot, sy) << (octaves - 1 - o);
      }
      auto hv = static_cast<std::uint16_t>(sum / denom);
      std::size_t i = static_cast<std::size_t>(y) * w + x;
      height[i] = hv;
      std::uint8_t b = 0;
      for (auto band : bands)
        if (hv >= band) ++b;
      biome[i] = b;
    }
  bool is_default = bands.size() == 5 && std::equal(bands.begin(), bands.end(), kDefaultBands);
  Value lg = Value::object();
  static constexpr const char* kNames[6] = {"deep_water", "water", "beach", "grass", "forest", "mountain"};
  for (std::size_t k = 0; k <= bands.size(); ++k)
    lg.set(std::to_string(k), S(is_default ? kNames[k] : "biome_" + std::to_string(k)));
  Value layers = Value::object();
  layers.set("tiles", make_layer_u8(biome));
  layers.set("height", make_layer_u16(height));
  out.grid = make_grid(w, h, std::move(lg), std::move(layers));
  std::uint64_t mn = 65535, mx = 0, total = 0;
  std::vector<std::int64_t> counts(bands.size() + 1, 0);
  for (std::size_t i = 0; i < n; ++i) {
    mn = std::min<std::uint64_t>(mn, height[i]);
    mx = std::max<std::uint64_t>(mx, height[i]);
    total += height[i];
    ++counts[biome[i]];
  }
  out.stats.set("min_height", I(static_cast<std::int64_t>(mn)));
  out.stats.set("max_height", I(static_cast<std::int64_t>(mx)));
  out.stats.set("mean_height", I(static_cast<std::int64_t>(total / n)));
  for (std::size_t k = 0; k < counts.size(); ++k) out.stats.set("biome_" + std::to_string(k), I(counts[k]));
}

}  // namespace sw::gen
