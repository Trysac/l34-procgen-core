// building.floorplan (spec 11).
#include <algorithm>
#include <tuple>

#include "gen_common.hpp"

namespace sw::gen {

namespace {

constexpr std::string_view kRoomTypes[] = {"living", "kitchen", "dining", "bedroom", "bath", "storage",
                                           "workshop", "office", "common", "guard", "lookout"};
constexpr std::string_view kModules[] = {"floor", "wall", "wall_window", "door", "corner", "stairs", "roof_flat", "roof_edge"};
enum Module { kFloor, kWall, kWindow, kDoor, kCorner, kStairs, kRoofFlat, kRoofEdge };

struct Room {
  std::string type;
  std::int64_t min_area;
  int floor = 0, region = 0;  // region 0 = A, 1 = B
  std::int64_t need = 0, len = 0, start = 0;
};

struct Placement {
  int module;
  std::int64_t x, y, floor, rot;
};

}  // namespace

void run_building(const Value& params, Pcg32& rng, Errors& errors, Output& out) {
  Params P(params, errors);
  const int w = static_cast<int>(P.integer("w", 8, 5, 32));
  const int h = static_cast<int>(P.integer("h", 6, 5, 32));
  const int floors = static_cast<int>(P.integer("floors", 2, 1, 4));
  const std::string side = P.enumeration("entrance_side", "S", {"N", "E", "S", "W"});
  std::vector<Room> rooms = {{"living", 8}, {"kitchen", 4}, {"bath", 2}, {"bedroom", 6}, {"bedroom", 4}};
  if (const Value* v = P.raw("rooms")) {
    bool okr = v->is_array() && !v->arr.empty() && v->arr.size() <= 32;
    std::vector<Room> rs;
    if (okr)
      for (const auto& e : v->arr) {
        const Value* t = e.is_object() ? e.find("type") : nullptr;
        const Value* a = e.is_object() ? e.find("min_area") : nullptr;
        if (!t || !a || e.obj.size() != 2 || !t->is_string() || !a->is_integer() || a->i < 1 || a->i > 256 ||
            std::find(std::begin(kRoomTypes), std::end(kRoomTypes), t->s) == std::end(kRoomTypes)) {
          okr = false;
          break;
        }
        rs.push_back(Room{t->s, a->i});
      }
    if (okr) rooms = std::move(rs);
    else P.error("rooms", "invalid");
  }
  P.finish();
  if (errors.stop()) return;
  out.params.set("w", I(w));
  out.params.set("h", I(h));
  out.params.set("floors", I(floors));
  out.params.set("entrance_side", S(side));
  Value rv = Value::array();
  for (const auto& r : rooms) {
    Value o = Value::object();
    o.set("type", S(r.type));
    o.set("min_area", I(r.min_area));
    rv.push(std::move(o));
  }
  out.params.set("rooms", std::move(rv));

  const bool vertical = side == "N" || side == "S";
  const int hpos = vertical ? static_cast<int>(rng.range(2, w - 3)) : static_cast<int>(rng.range(2, h - 3));
  const std::int64_t L = vertical ? h : w;
  const std::int64_t depth[2] = {hpos, (vertical ? w : h) - hpos - 1};
  std::int64_t stairs_t = -1;
  if (floors > 1) stairs_t = rng.range(1, L - 2);

  // Assignment.
  {
    int f = 0;
    std::int64_t rem[2] = {L, L};
    for (std::size_t ri = 0; ri < rooms.size(); ++ri) {
      Room& r = rooms[ri];
      bool placed = false;
      while (!placed) {
        std::int64_t need[2] = {(r.min_area + depth[0] - 1) / depth[0], (r.min_area + depth[1] - 1) / depth[1]};
        int first = rem[1] > rem[0] ? 1 : 0;
        for (int k : {first, 1 - first}) {
          if (need[k] <= rem[k]) {
            r.floor = f;
            r.region = k;
            r.need = need[k];
            r.len = need[k];
            rem[k] -= need[k];
            placed = true;
            break;
          }
        }
        if (!placed) {
          ++f;
          rem[0] = rem[1] = L;
          if (f == floors) {
            // Not in spec 11; matches the C# reference (see cpp/SPEC-FINDINGS.md, F1).
            out.status = Status::contradiction;
            out.stats.set("rooms_placed", I(static_cast<std::int64_t>(ri)));
            return;
          }
        }
      }
    }
  }
  int floors_used = 0;
  for (const auto& r : rooms) floors_used = std::max(floors_used, r.floor + 1);
  // Slack and layout.
  for (int f = 0; f < floors; ++f)
    for (int k = 0; k < 2; ++k) {
      std::vector<std::size_t> rs;
      std::int64_t sum = 0;
      for (std::size_t i = 0; i < rooms.size(); ++i)
        if (rooms[i].floor == f && rooms[i].region == k) {
          rs.push_back(i);
          sum += rooms[i].need;
        }
      if (rs.empty()) continue;
      for (std::int64_t s = 0; s < L - sum; ++s) rooms[rs[rng.bounded(static_cast<std::uint32_t>(rs.size()))]].len += 1;
      std::int64_t pos = 0;
      for (auto i : rs) {
        rooms[i].start = pos;
        pos += rooms[i].len;
      }
    }
  // Labels and rectangles.
  const std::size_t n = static_cast<std::size_t>(w) * static_cast<std::size_t>(h);
  std::vector<std::vector<std::uint8_t>> labels(static_cast<std::size_t>(floors), std::vector<std::uint8_t>(n, 0));
  auto cell_at = [&](std::int64_t along, std::int64_t across) {  // along hall, across = absolute coordinate
    return vertical ? std::pair{across, along} : std::pair{along, across};
  };
  struct RectI { std::int64_t x, y, w, h; };
  std::vector<RectI> rects;
  for (std::size_t i = 0; i < rooms.size(); ++i) {
    const Room& r = rooms[i];
    std::int64_t a0 = r.region == 0 ? 0 : hpos + 1, ad = depth[r.region];
    RectI rc = vertical ? RectI{a0, r.start, ad, r.len} : RectI{r.start, a0, r.len, ad};
    rects.push_back(rc);
    for (std::int64_t y = rc.y; y < rc.y + rc.h; ++y)
      for (std::int64_t x = rc.x; x < rc.x + rc.w; ++x)
        labels[static_cast<std::size_t>(r.floor)][static_cast<std::size_t>(y * w + x)] = static_cast<std::uint8_t>(i + 1);
  }
  std::int64_t sx = -1, sy = -1;
  if (stairs_t >= 0) {
    auto [x, y] = cell_at(stairs_t, hpos);
    sx = x;
    sy = y;
    for (auto& lb : labels) lb[static_cast<std::size_t>(sy * w + sx)] = 255;
  }
  // Doors: (cell x, y, rot) of the west/north cell of each door edge.
  struct Door { int floor; std::int64_t x, y, rot; };
  std::vector<Door> doors;
  for (const auto& r : rooms) {
    std::int64_t i = rng.bounded(static_cast<std::uint32_t>(r.len));
    std::int64_t along = r.start + i;
    std::int64_t across = r.region == 0 ? hpos - 1 : hpos;  // west/north cell of the edge
    auto [x, y] = cell_at(along, across);
    doors.push_back(Door{r.floor, x, y, vertical ? 1 : 2});
  }
  // Entrance cell.
  std::int64_t ex, ey;
  int eside = side == "N" ? 0 : side == "E" ? 1 : side == "S" ? 2 : 3;
  switch (eside) {
    case 0: ex = hpos; ey = 0; break;
    case 1: ex = w - 1; ey = hpos; break;
    case 2: ex = hpos; ey = h - 1; break;
    default: ex = 0; ey = hpos; break;
  }
  std::vector<Placement> pl;
  std::int64_t windows = 0, interior_doors = 0, stairs = 0;
  for (int f = 0; f < floors; ++f) {
    const auto& lb = labels[static_cast<std::size_t>(f)];
    for (int y = 0; y < h; ++y)
      for (int x = 0; x < w; ++x) {
        const int dx[4] = {0, 1, 0, -1}, dy[4] = {-1, 0, 1, 0};
        std::uint8_t l = lb[static_cast<std::size_t>(y * w + x)];
        for (int d = 0; d < 4; ++d) {
          int nx = x + dx[d], ny = y + dy[d];
          if (nx >= 0 && ny >= 0 && nx < w && ny < h) continue;
          int mod;
          if (f == 0 && x == ex && y == ey && d == eside) mod = kDoor;
          else if (l != 0 && l != 255) mod = rng.bounded(100) < 40 ? kWindow : kWall;
          else mod = kWall;
          if (mod == kWindow) ++windows;
          pl.push_back(Placement{mod, x, y, f, d});
        }
      }
  }
  for (int f = 0; f < floors; ++f) {
    const auto& lb = labels[static_cast<std::size_t>(f)];
    for (int y = 0; y < h; ++y)
      for (int x = 0; x < w; ++x) {
        pl.push_back(Placement{kFloor, x, y, f, 0});
        std::uint8_t a = lb[static_cast<std::size_t>(y * w + x)];
        auto circ = [](std::uint8_t v) { return v == 0 || v == 255; };
        for (int d : {1, 2}) {
          int nx = x + (d == 1), ny = y + (d == 2);
          if (nx >= w || ny >= h) continue;
          std::uint8_t b = lb[static_cast<std::size_t>(ny * w + nx)];
          if (a == b || (circ(a) && circ(b))) continue;
          bool is_door = false;
          for (const auto& dr : doors)
            if (dr.floor == f && dr.x == x && dr.y == y && dr.rot == d) is_door = true;
          if (is_door) ++interior_doors;
          pl.push_back(Placement{is_door ? kDoor : kWall, x, y, f, d});
        }
      }
    if (stairs_t >= 0 && f <= floors - 2) {
      pl.push_back(Placement{kStairs, sx, sy, f, vertical ? 0 : 1});
      ++stairs;
    }
    pl.push_back(Placement{kCorner, 0, 0, f, 0});
    pl.push_back(Placement{kCorner, w - 1, 0, f, 1});
    pl.push_back(Placement{kCorner, w - 1, h - 1, f, 2});
    pl.push_back(Placement{kCorner, 0, h - 1, f, 3});
  }
  for (int y = 0; y < h; ++y)
    for (int x = 0; x < w; ++x) {
      bool edge = x == 0 || y == 0 || x == w - 1 || y == h - 1;
      pl.push_back(Placement{edge ? kRoofEdge : kRoofFlat, x, y, floors, 0});
    }
  std::sort(pl.begin(), pl.end(), [](const Placement& a, const Placement& b) {
    return std::tuple(a.floor, a.y, a.x, a.module, a.rot) < std::tuple(b.floor, b.y, b.x, b.module, b.rot);
  });
  for (const auto& p : pl) {
    Value o = Value::object();
    o.set("module", S(std::string(kModules[p.module])));
    o.set("x", I(p.x));
    o.set("y", I(p.y));
    o.set("floor", I(p.floor));
    o.set("rot", I(p.rot));
    out.placements.push(std::move(o));
  }
  // Graph.
  for (std::size_t i = 0; i < rooms.size(); ++i) {
    const RectI& rc = rects[i];
    out.nodes.push(node(static_cast<std::int64_t>(i) + 1, rc.x, rc.y, rc.w, rc.h, rooms[i].floor, {rooms[i].type}));
  }
  for (int f = 0; f < floors; ++f) {
    RectI hr = vertical ? RectI{hpos, 0, 1, h} : RectI{0, hpos, w, 1};
    out.nodes.push(node(100 + f, hr.x, hr.y, hr.w, hr.h, f, {"hall"}));
  }
  struct E { std::int64_t a, b; std::string kind; };
  std::vector<E> edges;
  for (std::size_t i = 0; i < rooms.size(); ++i) edges.push_back(E{static_cast<std::int64_t>(i) + 1, 100 + rooms[i].floor, "door"});
  for (int f = 0; f + 1 < floors; ++f) edges.push_back(E{100 + f, 101 + f, "stairs"});
  std::sort(edges.begin(), edges.end(), [](const E& x, const E& y) { return std::tie(x.a, x.b, x.kind) < std::tie(y.a, y.b, y.kind); });
  for (auto& e : edges) {
    Value o = Value::object();
    o.set("a", I(e.a));
    o.set("b", I(e.b));
    o.set("kind", S(e.kind));
    out.edges.push(std::move(o));
  }
  Value layers = Value::object();
  layers.set("tiles", make_layer_u8(labels[0]));
  for (int f = 1; f < floors; ++f) layers.set("floor" + std::to_string(f), make_layer_u8(labels[static_cast<std::size_t>(f)]));
  out.grid = make_grid(w, h, legend({{"0", "circulation"}, {"255", "stairs"}}), std::move(layers));
  add_marker(out, "entrance", ex, ey);
  out.stats.set("rooms", I(static_cast<std::int64_t>(rooms.size())));
  out.stats.set("floors_used", I(floors_used));
  out.stats.set("windows", I(windows));
  out.stats.set("interior_doors", I(interior_doors));
  out.stats.set("placements", I(static_cast<std::int64_t>(pl.size())));
  out.stats.set("stairs", I(stairs));
}

}  // namespace sw::gen
