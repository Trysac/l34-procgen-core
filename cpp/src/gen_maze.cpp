// Mazes (spec 4).
#include <algorithm>
#include <bit>
#include <deque>
#include <numeric>

#include "gen_common.hpp"

namespace sw::gen {

namespace {

constexpr int kDx[4] = {0, 1, 0, -1};
constexpr int kDy[4] = {-1, 0, 1, 0};

struct Maze {
  int w, h, cw, ch, n;
  std::vector<std::uint8_t> tiles;
  std::vector<std::uint8_t> open;  // passage bit mask per cell (bit d)
  std::int64_t passages = 0;

  Maze(int w_, int h_) : w(w_), h(h_), cw((w_ - 1) / 2), ch((h_ - 1) / 2), n(cw * ch),
                         tiles(static_cast<std::size_t>(w_) * h_, 0), open(static_cast<std::size_t>(cw) * ch, 0) {}

  int tile_index(int k) const { return (2 * (k / cw) + 1) * w + 2 * (k % cw) + 1; }
  void mark(int k) { tiles[static_cast<std::size_t>(tile_index(k))] = 1; }
  // Neighbour cell of k in direction d, or -1.
  int nb(int k, int d) const {
    int i = k % cw + kDx[d], j = k / cw + kDy[d];
    if (i < 0 || j < 0 || i >= cw || j >= ch) return -1;
    return j * cw + i;
  }
  int carve(int k, int d) {
    int m = nb(k, d);
    open[static_cast<std::size_t>(k)] |= static_cast<std::uint8_t>(1u << d);
    open[static_cast<std::size_t>(m)] |= static_cast<std::uint8_t>(1u << ((d + 2) & 3));
    int t = tile_index(k);
    tiles[static_cast<std::size_t>(t + kDy[d] * w + kDx[d])] = 1;
    tiles[static_cast<std::size_t>(t)] = 1;
    mark(m);
    ++passages;
    return m;
  }
  int degree(int k) const { return std::popcount(static_cast<unsigned>(open[static_cast<std::size_t>(k)])); }
};

std::uint32_t u32(std::size_t v) { return static_cast<std::uint32_t>(v); }

void backtracker(Maze& m, Pcg32& rng) {
  std::vector<std::uint8_t> vis(static_cast<std::size_t>(m.n), 0);
  int start = static_cast<int>(rng.bounded(u32(m.n)));
  vis[static_cast<std::size_t>(start)] = 1;
  m.mark(start);
  std::vector<int> stack{start};
  int U[4];
  while (!stack.empty()) {
    int c = stack.back();
    int nu = 0;
    for (int d = 0; d < 4; ++d) {
      int q = m.nb(c, d);
      if (q >= 0 && !vis[static_cast<std::size_t>(q)]) U[nu++] = d;
    }
    if (nu == 0) { stack.pop_back(); continue; }
    int d = U[rng.bounded(u32(nu))];
    int q = m.carve(c, d);
    vis[static_cast<std::size_t>(q)] = 1;
    stack.push_back(q);
  }
}

void prim(Maze& m, Pcg32& rng) {
  std::vector<std::uint8_t> in(static_cast<std::size_t>(m.n), 0), inF(static_cast<std::size_t>(m.n), 0);
  std::vector<int> F;
  int start = static_cast<int>(rng.bounded(u32(m.n)));
  in[static_cast<std::size_t>(start)] = 1;
  m.mark(start);
  auto add_front = [&](int c) {
    for (int d = 0; d < 4; ++d) {
      int q = m.nb(c, d);
      if (q >= 0 && !in[static_cast<std::size_t>(q)] && !inF[static_cast<std::size_t>(q)]) {
        inF[static_cast<std::size_t>(q)] = 1;
        F.push_back(q);
      }
    }
  };
  add_front(start);
  int D[4];
  while (!F.empty()) {
    std::size_t i = rng.bounded(u32(F.size()));
    int f = F[i];
    F[i] = F.back();
    F.pop_back();
    inF[static_cast<std::size_t>(f)] = 0;
    int nd = 0;
    for (int d = 0; d < 4; ++d) {
      int q = m.nb(f, d);
      if (q >= 0 && in[static_cast<std::size_t>(q)]) D[nd++] = d;
    }
    int d = D[rng.bounded(u32(nd))];
    m.carve(f, d);
    in[static_cast<std::size_t>(f)] = 1;
    add_front(f);
  }
}

int find(std::vector<int>& p, int x) {
  while (p[static_cast<std::size_t>(x)] != x) {
    p[static_cast<std::size_t>(x)] = p[static_cast<std::size_t>(p[static_cast<std::size_t>(x)])];
    x = p[static_cast<std::size_t>(x)];
  }
  return x;
}

void kruskal(Maze& m, Pcg32& rng) {
  struct E { int k, d; };
  std::vector<E> edges;
  for (int k = 0; k < m.n; ++k) {
    int i = k % m.cw, j = k / m.cw;
    if (i + 1 < m.cw) edges.push_back({k, 1});
    if (j + 1 < m.ch) edges.push_back({k, 2});
  }
  rng.shuffle(std::span<E>(edges));
  std::vector<int> parent(static_cast<std::size_t>(m.n));
  std::iota(parent.begin(), parent.end(), 0);
  for (int k = 0; k < m.n; ++k) m.mark(k);
  for (auto e : edges) {
    int a = find(parent, e.k), b = find(parent, m.nb(e.k, e.d));
    if (a != b) {
      parent[static_cast<std::size_t>(a)] = b;
      m.carve(e.k, e.d);
    }
  }
}

void wilson(Maze& m, Pcg32& rng) {
  std::vector<std::uint8_t> in(static_cast<std::size_t>(m.n), 0), walk(static_cast<std::size_t>(m.n), 0);
  int root = static_cast<int>(rng.bounded(u32(m.n)));
  in[static_cast<std::size_t>(root)] = 1;
  m.mark(root);
  int V[4];
  for (int k = 0; k < m.n; ++k) {
    if (in[static_cast<std::size_t>(k)]) continue;
    int cur = k;
    while (!in[static_cast<std::size_t>(cur)]) {
      int nv = 0;
      for (int d = 0; d < 4; ++d)
        if (m.nb(cur, d) >= 0) V[nv++] = d;
      int d = V[rng.bounded(u32(nv))];
      walk[static_cast<std::size_t>(cur)] = static_cast<std::uint8_t>(d);
      cur = m.nb(cur, d);
    }
    cur = k;
    while (!in[static_cast<std::size_t>(cur)]) {
      in[static_cast<std::size_t>(cur)] = 1;
      cur = m.carve(cur, walk[static_cast<std::size_t>(cur)]);
    }
  }
}

void eller(Maze& m, Pcg32& rng) {
  // O(w) memory and near-linear time per row: labels are relabelled by first occurrence at the
  // start of every row (so they stay <= 2*cw) and merges use a union-find over labels. Only the
  // partition matters for the output (spec 4), so this is draw-for-draw identical to the
  // replace-all formulation of the spec.
  const int cw = m.cw;
  const std::size_t cap = static_cast<std::size_t>(2 * cw + 2);
  std::vector<int> set(static_cast<std::size_t>(cw), 0), parent(cap), map(cap), cnt(cap);
  std::vector<std::uint8_t> down(static_cast<std::size_t>(cw), 0), has_down(cap), seen(cap);
  auto idx = [](int i) { return static_cast<std::size_t>(i); };
  auto find = [&](int x) {
    while (parent[idx(x)] != x) {
      parent[idx(x)] = parent[idx(parent[idx(x)])];
      x = parent[idx(x)];
    }
    return x;
  };
  int next = 1;
  for (int j = 0; j < m.ch; ++j) {
    for (int i = 0; i < cw; ++i) {
      m.mark(j * cw + i);
      if (set[idx(i)] == 0) set[idx(i)] = next++;
    }
    std::fill(map.begin(), map.end(), 0);
    int used = 0;
    for (int i = 0; i < cw; ++i) {
      int& v = map[idx(set[idx(i)])];
      if (v == 0) v = ++used;
      set[idx(i)] = v;
    }
    next = used + 1;
    for (std::size_t l = 0; l < cap; ++l) parent[l] = static_cast<int>(l);
    const bool last = j == m.ch - 1;
    for (int i = 0; i + 1 < cw; ++i) {
      int a = find(set[idx(i)]), b = find(set[idx(i + 1)]);
      if (a == b) continue;
      if (last || rng.bounded(2) == 0) {
        m.carve(j * cw + i, 1);
        parent[idx(b)] = a;
      }
    }
    for (int i = 0; i < cw; ++i) set[idx(i)] = find(set[idx(i)]);
    if (last) break;
    std::fill(cnt.begin(), cnt.end(), 0);
    std::fill(has_down.begin(), has_down.end(), 0);
    std::fill(seen.begin(), seen.end(), 0);
    for (int i = 0; i < cw; ++i) {
      down[idx(i)] = rng.bounded(2) == 0 ? 1 : 0;
      ++cnt[idx(set[idx(i)])];
      if (down[idx(i)]) has_down[idx(set[idx(i)])] = 1;
    }
    for (int i = 0; i < cw; ++i) {
      int s = set[idx(i)];
      if (seen[idx(s)]) continue;
      seen[idx(s)] = 1;
      if (has_down[idx(s)]) continue;
      std::uint32_t pick = rng.bounded(static_cast<std::uint32_t>(cnt[idx(s)]));
      for (int x = i; x < cw; ++x) {
        if (set[idx(x)] != s) continue;
        if (pick == 0) { down[idx(x)] = 1; break; }
        --pick;
      }
    }
    for (int i = 0; i < cw; ++i) {
      if (down[idx(i)]) m.carve(j * cw + i, 2);
      else set[idx(i)] = 0;
    }
  }
}

// Fenwick tree over insertion slots for order statistics.
struct Fenwick {
  std::vector<int> t;
  int n, log;
  explicit Fenwick(int n_) : t(static_cast<std::size_t>(n_) + 1, 0), n(n_), log(1) {
    while ((1 << log) <= n) ++log;
  }
  void add(int i, int v) {
    for (++i; i <= n; i += i & -i) t[static_cast<std::size_t>(i)] += v;
  }
  // Slot of the k-th (0-based) alive element.
  int kth(int k) const {
    int pos = 0;
    for (int b = 1 << log; b > 0; b >>= 1) {
      int np = pos + b;
      if (np <= n && t[static_cast<std::size_t>(np)] <= k) {
        pos = np;
        k -= t[static_cast<std::size_t>(np)];
      }
    }
    return pos;  // 0-based slot
  }
};

void growing_tree(Maze& m, Pcg32& rng, std::int64_t newest, std::int64_t random) {
  std::vector<std::uint8_t> vis(static_cast<std::size_t>(m.n), 0);
  std::vector<int> slots;
  slots.reserve(static_cast<std::size_t>(m.n));
  Fenwick fw(m.n);
  int len = 0;
  int start = static_cast<int>(rng.bounded(u32(m.n)));
  vis[static_cast<std::size_t>(start)] = 1;
  m.mark(start);
  slots.push_back(start);
  fw.add(0, 1);
  len = 1;
  int U[4];
  while (len > 0) {
    std::int64_t r = rng.bounded(100);
    int idx;
    if (r < newest) idx = len - 1;
    else if (r < newest + random) idx = static_cast<int>(rng.bounded(u32(len)));
    else idx = 0;
    int slot = fw.kth(idx);
    int c = slots[static_cast<std::size_t>(slot)];
    int nu = 0;
    for (int d = 0; d < 4; ++d) {
      int q = m.nb(c, d);
      if (q >= 0 && !vis[static_cast<std::size_t>(q)]) U[nu++] = d;
    }
    if (nu == 0) {
      fw.add(slot, -1);
      --len;
      continue;
    }
    int d = U[rng.bounded(u32(nu))];
    int q = m.carve(c, d);
    vis[static_cast<std::size_t>(q)] = 1;
    fw.add(static_cast<int>(slots.size()), 1);
    slots.push_back(q);
    ++len;
  }
}

std::vector<int> bfs(const Maze& m, int src) {
  std::vector<int> dist(static_cast<std::size_t>(m.n), -1);
  std::vector<int> q;
  q.reserve(static_cast<std::size_t>(m.n));
  dist[static_cast<std::size_t>(src)] = 0;
  q.push_back(src);
  for (std::size_t h = 0; h < q.size(); ++h) {
    int c = q[h];
    for (int d = 0; d < 4; ++d) {
      if (!(m.open[static_cast<std::size_t>(c)] & (1u << d))) continue;
      int nn = m.nb(c, d);
      if (dist[static_cast<std::size_t>(nn)] < 0) {
        dist[static_cast<std::size_t>(nn)] = dist[static_cast<std::size_t>(c)] + 1;
        q.push_back(nn);
      }
    }
  }
  return dist;
}

int farthest(const std::vector<int>& dist) {
  int best = 0;
  for (std::size_t k = 0; k < dist.size(); ++k)
    if (dist[k] > dist[static_cast<std::size_t>(best)]) best = static_cast<int>(k);
  return best;
}

}  // namespace

void run_maze(std::string_view id, const Value& params, Pcg32& rng, Errors& errors, Output& out) {
  Params P(params, errors);
  std::int64_t w = P.integer("w", 31, 5, 1025);
  if (P.ok("w") && w % 2 == 0) P.error("w", "odd");
  std::int64_t h = P.integer("h", 31, 5, 1025);
  if (P.ok("h") && h % 2 == 0) P.error("h", "odd");
  std::int64_t braid = P.integer("braid", 0, 0, 100);
  const bool gt = id == "maze.growing_tree";
  std::int64_t mix[3] = {75, 25, 0};  // newest, random, oldest
  if (gt) {
    if (const Value* v = P.raw("mix")) {
      bool type_bad = !v->is_object(), range_bad = false;
      std::int64_t mm[3] = {0, 0, 0};
      if (!type_bad) {
        for (const auto& kv : v->obj) {
          int slot = kv.key == "newest" ? 0 : kv.key == "random" ? 1 : kv.key == "oldest" ? 2 : -1;
          if (slot < 0 || !kv.value.is_integer()) { type_bad = true; break; }
          if (kv.value.i < 0 || kv.value.i > 100) { range_bad = true; continue; }
          mm[slot] = kv.value.i;
        }
      }
      // One code per parameter (spec 2.2): type wins over range, range over sum.
      if (type_bad) P.error("mix", "type");
      else if (range_bad) P.error("mix", "range");
      if (!type_bad && !range_bad) {
        if (mm[0] + mm[1] + mm[2] != 100) P.error("mix", "sum");
        else std::copy(mm, mm + 3, mix);
      }
    }
  }
  P.finish();
  if (errors.stop()) return;

  out.params.set("w", I(w));
  out.params.set("h", I(h));
  out.params.set("braid", I(braid));
  if (gt) {
    Value mv = Value::object();
    mv.set("newest", I(mix[0]));
    mv.set("random", I(mix[1]));
    mv.set("oldest", I(mix[2]));
    out.params.set("mix", std::move(mv));
  }

  Maze m(static_cast<int>(w), static_cast<int>(h));
  if (id == "maze.backtracker") backtracker(m, rng);
  else if (id == "maze.prim") prim(m, rng);
  else if (id == "maze.kruskal") kruskal(m, rng);
  else if (id == "maze.wilson") wilson(m, rng);
  else if (id == "maze.eller") eller(m, rng);
  else growing_tree(m, rng, mix[0], mix[1]);

  // Braid.
  std::vector<int> D;
  for (int k = 0; k < m.n; ++k)
    if (m.degree(k) == 1) D.push_back(k);
  std::int64_t braided = 0;
  for (int c : D) {
    if (m.degree(c) != 1) continue;
    if (rng.bounded(100) >= static_cast<std::uint32_t>(braid)) continue;
    int C[4], nc = 0;
    for (int d = 0; d < 4; ++d)
      if (m.nb(c, d) >= 0 && !(m.open[static_cast<std::size_t>(c)] & (1u << d))) C[nc++] = d;
    if (nc == 0) continue;
    m.carve(c, C[rng.bounded(u32(nc))]);
    ++braided;
  }

  auto d0 = bfs(m, 0);
  int a = farthest(d0);
  auto da = bfs(m, a);
  int b = farthest(da);
  std::int64_t dead = 0, junc = 0, straight = 0, turns = 0;
  for (int k = 0; k < m.n; ++k) {
    int o = m.degree(k);
    unsigned bits = m.open[static_cast<std::size_t>(k)];
    if (o == 1) ++dead;
    else if (o >= 3) ++junc;
    else if (o == 2) {
      if (bits == 0b0101 || bits == 0b1010) ++straight;
      else ++turns;
    }
  }
  out.grid = make_grid(m.w, m.h, legend({{"0", "wall"}, {"1", "floor"}}), Value::object());
  out.grid.obj.back().value.set("tiles", make_layer_u8(m.tiles));
  int ta = m.tile_index(a), tb = m.tile_index(b);
  add_marker(out, "start", ta % m.w, ta / m.w);
  add_marker(out, "goal", tb % m.w, tb / m.w);
  out.stats.set("cells", I(m.n));
  out.stats.set("passages", I(m.passages));
  out.stats.set("dead_ends", I(dead));
  out.stats.set("junctions", I(junc));
  out.stats.set("straights", I(straight));
  out.stats.set("turns", I(turns));
  out.stats.set("longest_path", I(da[static_cast<std::size_t>(b)]));
  out.stats.set("braided", I(braided));
  out.stats.set("river_pct", I(straight * 100 / m.n));
}

}  // namespace sw::gen
