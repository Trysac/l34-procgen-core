// dungeon.bsp (spec 8) and dungeon.graph (spec 9).
#include <algorithm>
#include <cstdlib>
#include <numeric>

#include "gen_common.hpp"

namespace sw::gen {

namespace {

struct Rect {
  std::int64_t x, y, w, h;
  std::int64_t cx() const { return x + w / 2; }
  std::int64_t cy() const { return y + h / 2; }
};

struct Canvas {
  std::int64_t w, h;
  std::vector<std::uint8_t> t;
  void set(std::int64_t x, std::int64_t y) { t[static_cast<std::size_t>(y * w + x)] = 1; }
  void fill(const Rect& r) {
    for (std::int64_t y = r.y; y < r.y + r.h; ++y)
      for (std::int64_t x = r.x; x < r.x + r.w; ++x) set(x, y);
  }
  void hline(std::int64_t x0, std::int64_t x1, std::int64_t y) {
    for (std::int64_t x = std::min(x0, x1); x <= std::max(x0, x1); ++x) set(x, y);
  }
  void vline(std::int64_t y0, std::int64_t y1, std::int64_t x) {
    for (std::int64_t y = std::min(y0, y1); y <= std::max(y0, y1); ++y) set(x, y);
  }
  void l_horizontal_first(std::int64_t ax, std::int64_t ay, std::int64_t bx, std::int64_t by) {
    hline(ax, bx, ay);
    vline(ay, by, bx);
  }
  void l_vertical_first(std::int64_t ax, std::int64_t ay, std::int64_t bx, std::int64_t by) {
    vline(ay, by, ax);
    hline(ax, bx, by);
  }
};

struct Bsp {
  std::int64_t min_room, max_depth, minp;
  bool straight;
  Pcg32& rng;
  Canvas& cv;
  std::vector<Rect> rooms;
  std::vector<std::pair<int, int>> edges;
  std::int64_t max_leaf_depth = 0;

  void connect(int f0, int f1, int s0, int s1) {
    int ba = -1, bb = -1;
    std::int64_t best = 0;
    for (int a = f0; a < f1; ++a)
      for (int b = s0; b < s1; ++b) {
        const Rect &A = rooms[static_cast<std::size_t>(a)], &B = rooms[static_cast<std::size_t>(b)];
        std::int64_t d = std::abs(A.cx() - B.cx()) + std::abs(A.cy() - B.cy());
        if (ba < 0 || d < best) { best = d; ba = a; bb = b; }
      }
    const Rect &A = rooms[static_cast<std::size_t>(ba)], &B = rooms[static_cast<std::size_t>(bb)];
    if (!straight) {
      if (rng.bounded(2) == 0) cv.l_horizontal_first(A.cx(), A.cy(), B.cx(), B.cy());
      else cv.l_vertical_first(A.cx(), A.cy(), B.cx(), B.cy());
    } else {
      std::int64_t xlo = std::max(A.x, B.x), xhi = std::min(A.x + A.w - 1, B.x + B.w - 1);
      std::int64_t ylo = std::max(A.y, B.y), yhi = std::min(A.y + A.h - 1, B.y + B.h - 1);
      if (xlo <= xhi) cv.vline(A.cy(), B.cy(), (xlo + xhi) / 2);
      else if (ylo <= yhi) cv.hline(A.cx(), B.cx(), (ylo + yhi) / 2);
      else cv.l_horizontal_first(A.cx(), A.cy(), B.cx(), B.cy());
    }
    edges.emplace_back(std::min(ba, bb), std::max(ba, bb));
  }

  void node(Rect r, std::int64_t depth) {
    bool canV = r.w >= 2 * minp, canH = r.h >= 2 * minp;
    if (depth == max_depth || (!canV && !canH)) {
      std::int64_t rw = rng.range(min_room, r.w - 2);
      std::int64_t rh = rng.range(min_room, r.h - 2);
      std::int64_t x = r.x + rng.range(1, r.w - rw - 1);
      std::int64_t y = r.y + rng.range(1, r.h - rh - 1);
      Rect room{x, y, rw, rh};
      rooms.push_back(room);
      cv.fill(room);
      max_leaf_depth = std::max(max_leaf_depth, depth);
      return;
    }
    bool vertical;
    if (canV && canH) {
      if (r.w * 4 > r.h * 5) vertical = true;
      else if (r.h * 4 > r.w * 5) vertical = false;
      else vertical = rng.bounded(2) == 0;
    } else {
      vertical = canV;
    }
    Rect a, b;
    if (vertical) {
      std::int64_t s = rng.range(minp, r.w - minp);
      a = {r.x, r.y, s, r.h};
      b = {r.x + s, r.y, r.w - s, r.h};
    } else {
      std::int64_t s = rng.range(minp, r.h - minp);
      a = {r.x, r.y, r.w, s};
      b = {r.x, r.y + s, r.w, r.h - s};
    }
    int f0 = static_cast<int>(rooms.size());
    node(a, depth + 1);
    int s0 = static_cast<int>(rooms.size());
    node(b, depth + 1);
    int s1 = static_cast<int>(rooms.size());
    connect(f0, s0, s0, s1);
  }
};

}  // namespace

void run_bsp(const Value& params, Pcg32& rng, Errors& errors, Output& out) {
  Params P(params, errors);
  const std::int64_t w = P.integer("w", 64, 16, 513);
  const std::int64_t h = P.integer("h", 48, 16, 513);
  const std::int64_t min_room = P.integer("min_room", 4, 3, 32);
  const std::int64_t max_depth = P.integer("max_depth", 4, 1, 10);
  const std::string corridor = P.enumeration("corridor", "L", {"L", "straight"});
  if (P.ok("min_room") && P.ok("w") && P.ok("h") && (w - 2 < min_room + 2 || h - 2 < min_room + 2))
    P.error("min_room", "too_large");
  P.finish();
  if (errors.stop()) return;
  out.params.set("w", I(w));
  out.params.set("h", I(h));
  out.params.set("min_room", I(min_room));
  out.params.set("max_depth", I(max_depth));
  out.params.set("corridor", S(corridor));

  Canvas cv{w, h, std::vector<std::uint8_t>(static_cast<std::size_t>(w * h), 0)};
  Bsp b{min_room, max_depth, min_room + 2, corridor == "straight", rng, cv, {}, {}, 0};
  b.node(Rect{1, 1, w - 2, h - 2}, 0);
  std::sort(b.edges.begin(), b.edges.end());
  for (std::size_t i = 0; i < b.rooms.size(); ++i) {
    const Rect& r = b.rooms[i];
    out.nodes.push(node(static_cast<std::int64_t>(i), r.x, r.y, r.w, r.h, 0, {}));
  }
  for (auto [a, c] : b.edges) {
    Value e = Value::object();
    e.set("a", I(a));
    e.set("b", I(c));
    e.set("kind", S("corridor"));
    out.edges.push(std::move(e));
  }
  std::int64_t floor = 0;
  for (auto v : cv.t) floor += v;
  Value layers = Value::object();
  layers.set("tiles", make_layer_u8(cv.t));
  out.grid = make_grid(static_cast<int>(w), static_cast<int>(h), legend({{"0", "wall"}, {"1", "floor"}}), std::move(layers));
  add_marker(out, "start", b.rooms[0].cx(), b.rooms[0].cy());
  out.stats.set("rooms", I(static_cast<std::int64_t>(b.rooms.size())));
  out.stats.set("corridors", I(static_cast<std::int64_t>(b.edges.size())));
  out.stats.set("floor", I(floor));
  out.stats.set("depth", I(b.max_leaf_depth));
}

// ---------------- dungeon.graph ----------------

namespace {
struct GEdge {
  int a, b;
  std::int64_t wgt;
  int kind;  // 0 dropped, 1 mst, 2 loop
};
int uf_find(std::vector<int>& p, int x) {
  while (p[static_cast<std::size_t>(x)] != x) {
    p[static_cast<std::size_t>(x)] = p[static_cast<std::size_t>(p[static_cast<std::size_t>(x)])];
    x = p[static_cast<std::size_t>(x)];
  }
  return x;
}
}  // namespace

void run_dungeon_graph(const Value& params, Pcg32& rng, Errors& errors, Output& out) {
  Params P(params, errors);
  const int rooms = static_cast<int>(P.integer("rooms", 12, 4, 64));
  const std::int64_t w = P.integer("w", 64, 32, 512);
  const std::int64_t h = P.integer("h", 64, 32, 512);
  const std::int64_t min_size = P.integer("min_size", 4, 2, 32);
  const std::int64_t max_size = P.integer("max_size", 8, 2, 32);
  const std::int64_t loop_ratio = P.integer("loop_ratio", 15, 0, 100);
  if (P.ok("min_size") && P.ok("max_size") && min_size > max_size) P.error("min_size", "order");
  P.finish();
  if (errors.stop()) return;
  out.params.set("rooms", I(rooms));
  out.params.set("w", I(w));
  out.params.set("h", I(h));
  out.params.set("min_size", I(min_size));
  out.params.set("max_size", I(max_size));
  out.params.set("loop_ratio", I(loop_ratio));

  std::vector<Rect> R;
  for (int i = 0; i < rooms; ++i) {
    bool placed = false;
    for (int t = 0; t < 200 && !placed; ++t) {
      std::int64_t rw = rng.range(min_size, max_size);
      std::int64_t rh = rng.range(min_size, max_size);
      if (w - rw - 1 < 1 || h - rh - 1 < 1) continue;
      std::int64_t x = rng.range(1, w - rw - 1);
      std::int64_t y = rng.range(1, h - rh - 1);
      bool okp = true;
      for (const auto& B : R)
        if (x - 2 < B.x + B.w && B.x < x + rw + 2 && y - 2 < B.y + B.h && B.y < y + rh + 2) { okp = false; break; }
      if (okp) {
        R.push_back(Rect{x, y, rw, rh});
        placed = true;
      }
    }
    if (!placed) {
      out.status = Status::contradiction;
      out.stats.set("placed", I(static_cast<std::int64_t>(R.size())));
      return;
    }
  }
  const int n = rooms;
  std::vector<std::int64_t> px(static_cast<std::size_t>(n)), py(static_cast<std::size_t>(n));
  for (int i = 0; i < n; ++i) {
    px[static_cast<std::size_t>(i)] = R[static_cast<std::size_t>(i)].cx();
    py[static_cast<std::size_t>(i)] = R[static_cast<std::size_t>(i)].cy();
  }
  std::vector<std::uint8_t> adj(static_cast<std::size_t>(n * n), 0);
  bool any_tri = false;
  auto P_ = [&](int k) { return std::pair{px[static_cast<std::size_t>(k)], py[static_cast<std::size_t>(k)]}; };
  for (int i = 0; i < n; ++i)
    for (int j = i + 1; j < n; ++j)
      for (int k = j + 1; k < n; ++k) {
        auto [ax, ay] = P_(i);
        auto [bx0, by0] = P_(j);
        auto [cx0, cy0] = P_(k);
        std::int64_t o = (bx0 - ax) * (cy0 - ay) - (by0 - ay) * (cx0 - ax);
        if (o == 0) continue;
        int jj = j, kk = k;
        if (o < 0) std::swap(jj, kk);
        auto [bx, by] = P_(jj);
        auto [cx, cy] = P_(kk);
        bool keep = true;
        for (int m = 0; m < n && keep; ++m) {
          if (m == i || m == j || m == k) continue;
          auto [mx, my] = P_(m);
          std::int64_t adx = ax - mx, ady = ay - my, bdx = bx - mx, bdy = by - my, cdx = cx - mx, cdy = cy - my;
          std::int64_t inc = (adx * adx + ady * ady) * (bdx * cdy - cdx * bdy) -
                             (bdx * bdx + bdy * bdy) * (adx * cdy - cdx * ady) +
                             (cdx * cdx + cdy * cdy) * (adx * bdy - bdx * ady);
          if (inc > 0) keep = false;
        }
        if (keep) {
          any_tri = true;
          adj[static_cast<std::size_t>(i * n + j)] = 1;
          adj[static_cast<std::size_t>(i * n + k)] = 1;
          adj[static_cast<std::size_t>(j * n + k)] = 1;
        }
      }
  if (!any_tri) {
    std::vector<int> ord(static_cast<std::size_t>(n));
    std::iota(ord.begin(), ord.end(), 0);
    std::sort(ord.begin(), ord.end(), [&](int a, int b) {
      return std::tuple(px[static_cast<std::size_t>(a)], py[static_cast<std::size_t>(a)], a) <
             std::tuple(px[static_cast<std::size_t>(b)], py[static_cast<std::size_t>(b)], b);
    });
    for (std::size_t k = 0; k + 1 < ord.size(); ++k) {
      int a = std::min(ord[k], ord[k + 1]), b = std::max(ord[k], ord[k + 1]);
      adj[static_cast<std::size_t>(a * n + b)] = 1;
    }
  }
  std::vector<GEdge> E;
  for (int a = 0; a < n; ++a)
    for (int b = a + 1; b < n; ++b)
      if (adj[static_cast<std::size_t>(a * n + b)]) {
        std::int64_t dx = px[static_cast<std::size_t>(a)] - px[static_cast<std::size_t>(b)];
        std::int64_t dy = py[static_cast<std::size_t>(a)] - py[static_cast<std::size_t>(b)];
        E.push_back(GEdge{a, b, dx * dx + dy * dy, 0});
      }
  std::sort(E.begin(), E.end(), [](const GEdge& x, const GEdge& y) {
    return std::tuple(x.wgt, x.a, x.b) < std::tuple(y.wgt, y.a, y.b);
  });
  std::vector<int> parent(static_cast<std::size_t>(n));
  std::iota(parent.begin(), parent.end(), 0);
  std::int64_t mst = 0, loops = 0;
  for (auto& e : E) {
    int ra = uf_find(parent, e.a), rb = uf_find(parent, e.b);
    if (ra != rb) {
      parent[static_cast<std::size_t>(ra)] = rb;
      e.kind = 1;
      ++mst;
    }
  }
  for (auto& e : E)
    if (e.kind == 0 && rng.chance(static_cast<std::uint32_t>(loop_ratio))) {
      e.kind = 2;
      ++loops;
    }
  std::vector<GEdge> G;
  for (auto& e : E)
    if (e.kind != 0) G.push_back(e);
  std::vector<std::vector<int>> nb(static_cast<std::size_t>(n));
  for (auto& e : G) {
    nb[static_cast<std::size_t>(e.a)].push_back(e.b);
    nb[static_cast<std::size_t>(e.b)].push_back(e.a);
  }
  for (auto& v : nb) std::sort(v.begin(), v.end());

  int start = static_cast<int>(rng.bounded(static_cast<std::uint32_t>(n)));
  auto bfs = [&](int src, int blocked) {
    std::vector<int> dist(static_cast<std::size_t>(n), -1), q{src};
    dist[static_cast<std::size_t>(src)] = 0;
    for (std::size_t hd = 0; hd < q.size(); ++hd) {
      int c = q[hd];
      for (int m : nb[static_cast<std::size_t>(c)])
        if (m != blocked && dist[static_cast<std::size_t>(m)] < 0) {
          dist[static_cast<std::size_t>(m)] = dist[static_cast<std::size_t>(c)] + 1;
          q.push_back(m);
        }
    }
    return dist;
  };
  auto dist = bfs(start, -1);
  int boss = start;
  for (int k = 0; k < n; ++k)
    if (dist[static_cast<std::size_t>(k)] > dist[static_cast<std::size_t>(boss)]) boss = k;
  auto reach = bfs(start, boss);
  std::vector<int> cand;
  for (int k = 0; k < n; ++k)
    if (k != start && k != boss && reach[static_cast<std::size_t>(k)] >= 0) cand.push_back(k);
  int key = cand.empty() ? start : cand[rng.bounded(static_cast<std::uint32_t>(cand.size()))];
  std::vector<int> T, Pd;
  for (int k = 0; k < n; ++k)
    if (k != start && k != boss && k != key) T.push_back(k);
  for (int k : T)
    if (nb[static_cast<std::size_t>(k)].size() == 1) Pd.push_back(k);
  if (Pd.empty()) Pd = T;
  int treasure = Pd.empty() ? -1 : Pd[rng.bounded(static_cast<std::uint32_t>(Pd.size()))];

  Canvas cv{w, h, std::vector<std::uint8_t>(static_cast<std::size_t>(w * h), 0)};
  for (const auto& r : R) cv.fill(r);
  std::sort(G.begin(), G.end(), [](const GEdge& x, const GEdge& y) { return std::pair(x.a, x.b) < std::pair(y.a, y.b); });
  std::int64_t locked = 0, dead = 0;
  for (const auto& e : G) {
    cv.l_horizontal_first(px[static_cast<std::size_t>(e.a)], py[static_cast<std::size_t>(e.a)],
                          px[static_cast<std::size_t>(e.b)], py[static_cast<std::size_t>(e.b)]);
    bool lk = e.a == boss || e.b == boss;
    if (lk) ++locked;
    Value v = Value::object();
    v.set("a", I(e.a));
    v.set("b", I(e.b));
    v.set("kind", S(e.kind == 1 ? "mst" : "loop"));
    v.set("locked", Value::boolean_(lk));
    out.edges.push(std::move(v));
  }
  for (int k = 0; k < n; ++k) {
    if (nb[static_cast<std::size_t>(k)].size() == 1) ++dead;
    std::vector<std::string> tags;
    if (k == start) tags.emplace_back("start");
    if (k == boss) tags.emplace_back("boss");
    if (k == key) tags.emplace_back("key");
    if (k == treasure) tags.emplace_back("treasure");
    const Rect& r = R[static_cast<std::size_t>(k)];
    out.nodes.push(node(k, r.x, r.y, r.w, r.h, 0, std::move(tags)));
  }
  Value layers = Value::object();
  layers.set("tiles", make_layer_u8(cv.t));
  out.grid = make_grid(static_cast<int>(w), static_cast<int>(h), legend({{"0", "wall"}, {"1", "floor"}}), std::move(layers));
  add_marker(out, "start", R[static_cast<std::size_t>(start)].cx(), R[static_cast<std::size_t>(start)].cy());
  add_marker(out, "boss", R[static_cast<std::size_t>(boss)].cx(), R[static_cast<std::size_t>(boss)].cy());
  add_marker(out, "key", R[static_cast<std::size_t>(key)].cx(), R[static_cast<std::size_t>(key)].cy());
  if (treasure >= 0)
    add_marker(out, "treasure", R[static_cast<std::size_t>(treasure)].cx(), R[static_cast<std::size_t>(treasure)].cy());
  out.stats.set("rooms", I(n));
  out.stats.set("edges", I(static_cast<std::int64_t>(G.size())));
  out.stats.set("mst_edges", I(mst));
  out.stats.set("loops", I(loops));
  out.stats.set("boss_distance", I(dist[static_cast<std::size_t>(boss)]));
  out.stats.set("dead_ends", I(dead));
  out.stats.set("locked_edges", I(locked));
}

}  // namespace sw::gen
