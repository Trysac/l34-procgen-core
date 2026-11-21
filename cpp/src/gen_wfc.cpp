// wfc.tiled (spec 10).
#include <algorithm>
#include <cstdlib>
#include <bit>
#include <queue>
#include <tuple>

#include "gen_common.hpp"
#include "tilesets.hpp"

namespace sw {

namespace {
struct Embedded {
  std::string_view name;
  std::string_view json;
};
constexpr Embedded kEmbedded[] = {
#include "tilesets_data.inc"
};
}  // namespace

std::span<const std::pair<std::string_view, std::string_view>> embedded_tilesets() {
  static const std::vector<std::pair<std::string_view, std::string_view>> v = [] {
    std::vector<std::pair<std::string_view, std::string_view>> r;
    for (const auto& e : kEmbedded) r.emplace_back(e.name, e.json);
    return r;
  }();
  return v;
}

bool parse_tileset(const json::Value& v, Tileset& out) {
  if (!v.is_object()) return false;
  const json::Value* tiles = v.find("tiles");
  if (tiles == nullptr || !tiles->is_array() || tiles->arr.empty() || tiles->arr.size() > 64) return false;
  out.tiles.clear();
  for (const auto& t : tiles->arr) {
    if (!t.is_object() || t.obj.size() != 3) return false;
    const json::Value *name = t.find("name"), *weight = t.find("weight"), *sockets = t.find("sockets");
    if (!name || !weight || !sockets) return false;
    if (!name->is_string() || name->s.empty() || name->s.size() > 32) return false;
    for (char c : name->s)
      if (!((c >= 'a' && c <= 'z') || (c >= '0' && c <= '9') || c == '_')) return false;
    for (const auto& o : out.tiles)
      if (o.name == name->s) return false;
    if (!weight->is_integer() || weight->i < 1 || weight->i > 1000) return false;
    if (!sockets->is_array() || sockets->arr.size() != 4) return false;
    Tile tile;
    tile.name = name->s;
    tile.weight = static_cast<std::uint32_t>(weight->i);
    for (int d = 0; d < 4; ++d) {
      const auto& s = sockets->arr[static_cast<std::size_t>(d)];
      if (!s.is_integer() || s.i < 0 || s.i > 255) return false;
      tile.sockets[d] = static_cast<int>(s.i);
    }
    out.tiles.push_back(std::move(tile));
  }
  return true;
}

const Tileset* builtin_tileset(std::string_view name) {
  static const std::vector<std::pair<std::string, Tileset>> sets = [] {
    std::vector<std::pair<std::string, Tileset>> r;
    for (const auto& e : kEmbedded) {
      json::Value v;
      Tileset ts;
      // The built-in files carry extra descriptive keys; only "tiles" matters.
      if (json::parse(e.json, v) != json::ParseError::none) std::abort();
      json::Value only = json::Value::object();
      if (const json::Value* t = v.find("tiles")) only.set("tiles", *t);
      if (!parse_tileset(only, ts) || ts.tiles.empty()) std::abort();
      r.emplace_back(std::string(e.name), std::move(ts));
    }
    return r;
  }();
  for (const auto& [n, ts] : sets)
    if (n == name) return &ts;
  return nullptr;
}

namespace gen {

namespace {

constexpr int kDx[4] = {0, 1, 0, -1};
constexpr int kDy[4] = {-1, 0, 1, 0};

struct Wfc {
  int w, h, nt;
  std::vector<std::uint64_t> dom;
  std::uint64_t compat[64][4];
  std::vector<std::pair<int, std::uint64_t>> trail;
  std::vector<int> queue;
  std::vector<std::uint8_t> queued;
  using Entry = std::tuple<int, std::uint32_t, int>;
  std::priority_queue<Entry, std::vector<Entry>, std::greater<>> heap;
  std::vector<std::uint32_t> prio;

  int nbr(int c, int d) const {
    int x = c % w + kDx[d], y = c / w + kDy[d];
    if (x < 0 || y < 0 || x >= w || y >= h) return -1;
    return y * w + x;
  }
  void note(int c) {
    int pc = std::popcount(dom[static_cast<std::size_t>(c)]);
    if (pc > 1) heap.emplace(pc, prio[static_cast<std::size_t>(c)], c);
    if (heap.size() > 4 * dom.size() + 64) rebuild_heap();
  }
  // Drops stale entries: one entry per undecided cell. Selection is unchanged because entries
  // are validated against the current domain when popped.
  void rebuild_heap() {
    std::vector<Entry> fresh;
    fresh.reserve(dom.size());
    for (std::size_t c = 0; c < dom.size(); ++c) {
      int pc = std::popcount(dom[c]);
      if (pc > 1) fresh.emplace_back(pc, prio[c], static_cast<int>(c));
    }
    heap = std::priority_queue<Entry, std::vector<Entry>, std::greater<>>(std::greater<>(), std::move(fresh));
  }
  void change(int c, std::uint64_t nd) {
    trail.emplace_back(c, dom[static_cast<std::size_t>(c)]);
    dom[static_cast<std::size_t>(c)] = nd;
    note(c);
  }
  void enqueue(int c) {
    if (!queued[static_cast<std::size_t>(c)]) {
      queued[static_cast<std::size_t>(c)] = 1;
      queue.push_back(c);
    }
  }
  bool propagate() {
    bool ok = true;
    for (std::size_t qi = 0; qi < queue.size() && ok; ++qi) {
      int c = queue[qi];
      queued[static_cast<std::size_t>(c)] = 0;
      std::uint64_t dc = dom[static_cast<std::size_t>(c)];
      for (int d = 0; d < 4; ++d) {
        int n = nbr(c, d);
        if (n < 0) continue;
        std::uint64_t sup = 0;
        for (std::uint64_t m = dc; m; m &= m - 1) sup |= compat[std::countr_zero(m)][d];
        std::uint64_t cur = dom[static_cast<std::size_t>(n)];
        std::uint64_t nd = cur & sup;
        if (nd != cur) {
          change(n, nd);
          if (nd == 0) { ok = false; break; }
          enqueue(n);
        }
      }
    }
    for (int c : queue) queued[static_cast<std::size_t>(c)] = 0;
    queue.clear();
    return ok;
  }
};

}  // namespace

void run_wfc(const Value& params, Pcg32& rng, Errors& errors, Output& out) {
  Params P(params, errors);
  const int w = static_cast<int>(P.integer("w", 24, 2, 128));
  const int h = static_cast<int>(P.integer("h", 24, 2, 128));
  const std::int64_t max_bt = P.integer("max_backtracks", 200, 0, 10000);
  Tileset ts;
  Value ts_param = S("paths");
  if (const Value* v = P.raw("tileset")) {
    if (v->is_string()) {
      if (const Tileset* b = builtin_tileset(v->s)) { ts = *b; ts_param = *v; }
      else P.error("tileset", "invalid");
    } else if (v->is_object()) {
      if (parse_tileset(*v, ts) && v->obj.size() == 1) {
        ts_param = Value::object();
        Value arr = Value::array();
        for (const auto& t : ts.tiles) {
          Value o = Value::object();
          o.set("name", S(t.name));
          o.set("weight", I(t.weight));
          Value s = Value::array();
          for (int d = 0; d < 4; ++d) s.push(I(t.sockets[d]));
          o.set("sockets", std::move(s));
          arr.push(std::move(o));
        }
        ts_param.set("tiles", std::move(arr));
      } else {
        P.error("tileset", "invalid");
      }
    } else {
      P.error("tileset", "type");
    }
  } else {
    ts = *builtin_tileset("paths");
  }
  P.finish();
  if (errors.stop()) return;
  out.params.set("w", I(w));
  out.params.set("h", I(h));
  out.params.set("tileset", std::move(ts_param));
  out.params.set("max_backtracks", I(max_bt));

  const int nt = static_cast<int>(ts.tiles.size());
  const std::size_t n = static_cast<std::size_t>(w) * static_cast<std::size_t>(h);
  Wfc s{w, h, nt, {}, {}, {}, {}, {}, {}, {}};
  for (int t = 0; t < nt; ++t)
    for (int d = 0; d < 4; ++d) {
      std::uint64_t m = 0;
      for (int u = 0; u < nt; ++u)
        if (ts.tiles[static_cast<std::size_t>(t)].sockets[d] == ts.tiles[static_cast<std::size_t>(u)].sockets[(d + 2) & 3])
          m |= std::uint64_t{1} << u;
      s.compat[t][d] = m;
    }
  const std::uint64_t full = nt == 64 ? ~std::uint64_t{0} : (std::uint64_t{1} << nt) - 1;
  s.dom.assign(n, full);
  s.queued.assign(n, 0);
  s.prio.resize(n);
  for (std::size_t c = 0; c < n; ++c) s.prio[c] = rng.next_u32();
  for (std::size_t c = 0; c < n; ++c) {
    s.note(static_cast<int>(c));
    s.enqueue(static_cast<int>(c));
  }
  struct Decision {
    int cell, tile;
    std::size_t trail_pos;
  };
  std::vector<Decision> decisions;
  std::int64_t backtracks = 0, decisions_made = 0;
  bool ok = s.propagate();
  bool failed = !ok;
  std::vector<std::uint32_t> ws;
  std::vector<int> idx;
  while (!failed) {
    int cell = -1;
    while (!s.heap.empty()) {
      auto [pc, pr, c] = s.heap.top();
      if (std::popcount(s.dom[static_cast<std::size_t>(c)]) == pc) { cell = c; break; }
      s.heap.pop();
    }
    if (cell < 0) break;
    s.heap.pop();
    ws.clear();
    idx.clear();
    for (std::uint64_t m = s.dom[static_cast<std::size_t>(cell)]; m; m &= m - 1) {
      int t = std::countr_zero(m);
      idx.push_back(t);
      ws.push_back(ts.tiles[static_cast<std::size_t>(t)].weight);
    }
    int tile = idx[rng.weighted(std::span<const std::uint32_t>(ws))];
    decisions.push_back(Decision{cell, tile, s.trail.size()});
    ++decisions_made;
    s.change(cell, std::uint64_t{1} << tile);
    s.enqueue(cell);
    ok = s.propagate();
    while (!ok) {
      if (decisions.empty() || backtracks == max_bt) { failed = true; break; }
      ++backtracks;
      Decision dcs = decisions.back();
      decisions.pop_back();
      while (s.trail.size() > dcs.trail_pos) {
        auto [c, old] = s.trail.back();
        s.trail.pop_back();
        s.dom[static_cast<std::size_t>(c)] = old;
        s.note(c);
      }
      std::uint64_t nd = s.dom[static_cast<std::size_t>(dcs.cell)] & ~(std::uint64_t{1} << dcs.tile);
      s.change(dcs.cell, nd);
      if (nd == 0) { ok = false; continue; }
      s.enqueue(dcs.cell);
      ok = s.propagate();
    }
  }
  if (failed) {
    out.status = Status::contradiction;
    out.stats.set("backtracks", I(backtracks));
    out.stats.set("decisions", I(decisions_made));
    return;
  }
  std::vector<std::uint8_t> tiles(n);
  std::uint64_t seen = 0;
  for (std::size_t c = 0; c < n; ++c) {
    int t = std::countr_zero(s.dom[c]);
    tiles[c] = static_cast<std::uint8_t>(t);
    seen |= std::uint64_t{1} << t;
  }
  Value lg = Value::object();
  for (int t = 0; t < nt; ++t) lg.set(std::to_string(t), S(ts.tiles[static_cast<std::size_t>(t)].name));
  Value layers = Value::object();
  layers.set("tiles", make_layer_u8(tiles));
  out.grid = make_grid(w, h, std::move(lg), std::move(layers));
  out.stats.set("backtracks", I(backtracks));
  out.stats.set("decisions", I(decisions_made));
  out.stats.set("distinct_tiles", I(std::popcount(seen)));
}

}  // namespace gen
}  // namespace sw
