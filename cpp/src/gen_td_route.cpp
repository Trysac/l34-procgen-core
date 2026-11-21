// path.td_route (spec 7).
#include <algorithm>
#include <cstdlib>

#include "gen_common.hpp"

namespace sw::gen {

namespace {

constexpr int kDx[4] = {0, 1, 0, -1};
constexpr int kDy[4] = {-1, 0, 1, 0};
constexpr std::int64_t kBudget = 100000;

struct Td {
  int w, h;
  std::int64_t min_len, max_len, max_turns;
  std::vector<std::uint8_t> on_path, inR;
  std::vector<int> path;
  std::int64_t expansions_total = 0;
  int path_turns = 0;

  bool inside(int x, int y) const { return x >= 0 && y >= 0 && x < w && y < h; }
  bool border(int c) const {
    int x = c % w, y = c / w;
    return x == 0 || y == 0 || x == w - 1 || y == h - 1;
  }
  int edge(int side, int p) const {
    switch (side) {
      case 0: return p;                  // N (p,0)
      case 1: return p * w + (w - 1);    // E (w-1,p)
      case 2: return (h - 1) * w + p;    // S (p,h-1)
      default: return p * w;             // W (0,p)
    }
  }
  int side_len(int side) const { return side % 2 == 0 ? w : h; }
  int nbr(int c, int d) const {
    int x = c % w + kDx[d], y = c / w + kDy[d];
    return inside(x, y) ? y * w + x : -1;
  }
  bool nbr_on_path_except(int n, int except) const {
    for (int d = 0; d < 4; ++d) {
      int m = nbr(n, d);
      if (m >= 0 && m != except && on_path[static_cast<std::size_t>(m)]) return true;
    }
    return false;
  }

  struct Frame {
    int c, prev, len, turns;
    int dirs[4];
    int k;
  };

  // Returns 1 on success (path holds the route), 0 when exhausted, -1 when the budget is hit.
  // target >= 0: main route mode; target < 0: branch mode (join R).
  int search(int start, int target, Pcg32& rng) {
    std::int64_t expansions = 0;
    path.clear();
    path.push_back(start);
    on_path[static_cast<std::size_t>(start)] = 1;
    std::vector<Frame> st;
    auto enter = [&](int c, int prev, int len, int turns) -> bool {
      if (target >= 0 && c == target) return true;
      Frame f{c, prev, len, turns, {0, 1, 2, 3}, 0};
      rng.shuffle(std::span<int>(f.dirs, 4));
      st.push_back(f);
      return false;
    };
    auto unwind = [&] {
      for (int c : path) on_path[static_cast<std::size_t>(c)] = 0;
    };
    if (enter(start, -1, 1, 0)) { path_turns = 0; return 1; }
    const int tx = target >= 0 ? target % w : 0, ty = target >= 0 ? target / w : 0;
    while (!st.empty()) {
      Frame& f = st.back();
      if (f.k == 4) {
        on_path[static_cast<std::size_t>(f.c)] = 0;
        path.pop_back();
        st.pop_back();
        continue;
      }
      int d = f.dirs[f.k++];
      int n = nbr(f.c, d);
      if (n < 0 || on_path[static_cast<std::size_t>(n)]) continue;
      int nt = f.turns + ((f.prev != -1 && d != f.prev) ? 1 : 0);
      int nl = f.len + 1;
      if (target >= 0) {
        if (border(n) && n != target) continue;
        if (nt > max_turns) continue;
        if (nl > max_len) continue;
        int manh = std::abs(n % w - tx) + std::abs(n / w - ty);
        if (n != target && nl + manh > max_len) continue;
        if (n == target && nl < min_len) continue;
        if (nbr_on_path_except(n, f.c)) continue;
        if (++expansions > kBudget) { expansions_total += expansions; unwind(); return -1; }
        path.push_back(n);
        on_path[static_cast<std::size_t>(n)] = 1;
        int c = f.c;
        (void)c;
        if (enter(n, d, nl, nt)) { path_turns = nt; expansions_total += expansions; return 1; }
      } else {
        if (inR[static_cast<std::size_t>(n)]) { path_turns = f.turns; expansions_total += expansions; return 1; }
        if (border(n)) continue;
        if (nt > max_turns) continue;
        if (nl > max_len) continue;
        if (nbr_on_path_except(n, f.c)) continue;
        int q = 0;
        for (int dd = 0; dd < 4; ++dd) {
          int m = nbr(n, dd);
          if (m >= 0 && inR[static_cast<std::size_t>(m)]) ++q;
        }
        if (q > 1) continue;
        if (++expansions > kBudget) { expansions_total += expansions; unwind(); return -1; }
        path.push_back(n);
        on_path[static_cast<std::size_t>(n)] = 1;
        if (q == 1) { path_turns = nt; expansions_total += expansions; return 1; }
        enter(n, d, nl, nt);
      }
    }
    expansions_total += expansions;
    unwind();
    return 0;
  }
};

}  // namespace

void run_td_route(const Value& params, Pcg32& rng, Errors& errors, Output& out) {
  Params P(params, errors);
  const int w = static_cast<int>(P.integer("w", 24, 8, 128));
  const int h = static_cast<int>(P.integer("h", 16, 8, 128));
  const int spawns = static_cast<int>(P.integer("spawns", 1, 1, 3));
  const std::string goal = P.enumeration("goal", "E", {"N", "E", "S", "W"});
  const std::int64_t min_len = P.integer("min_len", 20, 2, 16384);
  const std::int64_t max_len = P.integer("max_len", 200, 2, 16384);
  const std::int64_t max_turns = P.integer("max_turns", 12, 0, 1000);
  const std::int64_t ratio = P.integer("buildable_ratio", 40, 0, 100);
  if (P.ok("min_len") && P.ok("max_len") && min_len > max_len) P.error("min_len", "order");
  P.finish();
  if (errors.stop()) return;
  out.params.set("w", I(w));
  out.params.set("h", I(h));
  out.params.set("spawns", I(spawns));
  out.params.set("goal", S(goal));
  out.params.set("min_len", I(min_len));
  out.params.set("max_len", I(max_len));
  out.params.set("max_turns", I(max_turns));
  out.params.set("buildable_ratio", I(ratio));

  const int gside = goal == "N" ? 0 : goal == "E" ? 1 : goal == "S" ? 2 : 3;
  const int s0 = (gside + 2) % 4;
  const std::size_t n = static_cast<std::size_t>(w) * static_cast<std::size_t>(h);
  Td td{w, h, min_len, max_len, max_turns, std::vector<std::uint8_t>(n, 0), std::vector<std::uint8_t>(n, 0), {}, 0, 0};
  std::int64_t attempts = 0;
  std::vector<int> spawn_cells;
  int target = -1;
  std::int64_t length = 0, turns = 0, branch_cells = 0;
  bool ok = false;
  for (int attempt = 1; attempt <= 4 && !ok; ++attempt) {
    ++attempts;
    int start = td.edge(s0, static_cast<int>(rng.range(1, td.side_len(s0) - 2)));
    target = td.edge(gside, static_cast<int>(rng.range(1, td.side_len(gside) - 2)));
    if (td.search(start, target, rng) == 1) {
      ok = true;
      spawn_cells.push_back(start);
      length = static_cast<std::int64_t>(td.path.size());
      turns = td.path_turns;
      for (int c : td.path) {
        td.inR[static_cast<std::size_t>(c)] = 1;
        td.on_path[static_cast<std::size_t>(c)] = 0;
      }
    }
  }
  for (int k = 1; k < spawns && ok; ++k) {
    int sk = k == 1 ? (s0 + 1) % 4 : (s0 + 3) % 4;
    bool bok = false;
    for (int attempt = 1; attempt <= 4 && !bok; ++attempt) {
      ++attempts;
      int start = td.edge(sk, static_cast<int>(rng.range(2, td.side_len(sk) - 3)));
      bool blocked = td.inR[static_cast<std::size_t>(start)] != 0;
      for (int d = 0; d < 4 && !blocked; ++d) {
        int m = td.nbr(start, d);
        if (m >= 0 && td.inR[static_cast<std::size_t>(m)]) blocked = true;
      }
      if (blocked) continue;
      if (td.search(start, -1, rng) == 1) {
        bok = true;
        spawn_cells.push_back(start);
        for (int c : td.path) {
          if (!td.inR[static_cast<std::size_t>(c)]) ++branch_cells;
          td.inR[static_cast<std::size_t>(c)] = 1;
          td.on_path[static_cast<std::size_t>(c)] = 0;
        }
      }
    }
    if (!bok) ok = false;
  }
  if (!ok) {
    out.status = Status::contradiction;
    out.stats.set("attempts", I(attempts));
    out.stats.set("expansions", I(td.expansions_total));
    return;
  }

  std::vector<std::uint8_t> tiles(n, 0);
  std::int64_t rcount = 0;
  for (std::size_t i = 0; i < n; ++i)
    if (td.inR[i]) { tiles[i] = 1; ++rcount; }
  std::int64_t free = static_cast<std::int64_t>(n) - rcount;
  std::int64_t want = free * ratio / 100;
  std::vector<int> cand;
  for (int y = 0; y < h; ++y)
    for (int x = 0; x < w; ++x) {
      if (td.inR[static_cast<std::size_t>(y * w + x)]) continue;
      bool nearR = false;
      for (int dy = -2; dy <= 2 && !nearR; ++dy)
        for (int dx = -2; dx <= 2 && !nearR; ++dx)
          if (td.inside(x + dx, y + dy) && td.inR[static_cast<std::size_t>((y + dy) * w + x + dx)]) nearR = true;
      if (nearR) cand.push_back(y * w + x);
    }
  rng.shuffle(std::span<int>(cand));
  std::int64_t nb = std::min<std::int64_t>(want, static_cast<std::int64_t>(cand.size()));
  for (std::int64_t k = 0; k < nb; ++k) tiles[static_cast<std::size_t>(cand[static_cast<std::size_t>(k)])] = 2;

  Value layers = Value::object();
  layers.set("tiles", make_layer_u8(tiles));
  out.grid = make_grid(w, h, legend({{"0", "empty"}, {"1", "path"}, {"2", "buildable"}}), std::move(layers));
  for (int c : spawn_cells) add_marker(out, "spawn", c % w, c / w);
  add_marker(out, "goal", target % w, target / w);
  out.stats.set("length", I(length));
  out.stats.set("turns", I(turns));
  out.stats.set("branch_cells", I(branch_cells));
  out.stats.set("buildable", I(nb));
  out.stats.set("expansions", I(td.expansions_total));
  out.stats.set("attempts", I(attempts));
}

}  // namespace sw::gen
