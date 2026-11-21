// Property tests: generator invariants over many seeds.
#include <algorithm>
#include <cstdlib>
#include <catch2/catch_test_macros.hpp>
#include <map>
#include <set>

#include "test_helpers.hpp"
#include "tilesets.hpp"

using swt::Doc;
using swt::run;

namespace {
const int kSeeds = [] {
  const char* e = std::getenv("SW_PROPERTY_SEEDS");
  int v = e ? std::atoi(e) : 0;
  return v > 0 ? v : 1000;
}();
const char* kMazes[] = {"maze.backtracker", "maze.prim", "maze.kruskal", "maze.wilson", "maze.eller", "maze.growing_tree"};
}  // namespace

TEST_CASE("mazes are spanning trees at braid 0", "[props][maze]") {
  for (const char* g : kMazes)
    for (std::uint64_t seed = 0; seed < kSeeds; ++seed) {
      int w = 5 + 2 * static_cast<int>(seed % 9), h = 5 + 2 * static_cast<int>((seed * 7) % 11);
      Doc d = run(g, seed, R"({"w":)" + std::to_string(w) + R"(,"h":)" + std::to_string(h) + "}");
      INFO(g << " seed " << seed);
      REQUIRE(d.status == sw::Status::ok);
      auto t = d.layer();
      int cells = ((w - 1) / 2) * ((h - 1) / 2), passages = 0, floor = 0;
      for (int y = 0; y < h; ++y)
        for (int x = 0; x < w; ++x) {
          if (t[static_cast<std::size_t>(y * w + x)] != 1) continue;
          ++floor;
          REQUIRE((x > 0 && y > 0 && x < w - 1 && y < h - 1));
          REQUIRE(!(x % 2 == 0 && y % 2 == 0));
          if ((x + y) % 2 == 1) ++passages;
        }
      CHECK(passages == cells - 1);
      CHECK(d.stat("passages") == cells - 1);
      CHECK(d.stat("cells") == cells);
      CHECK(d.stat("braided") == 0);
      CHECK(swt::flood(t, w, h, w + 1, [](std::uint32_t v) { return v == 1; }) == floor);
      CHECK(d.stat("dead_ends") + d.stat("junctions") + d.stat("straights") + d.stat("turns") == cells);
    }
}

TEST_CASE("braided mazes stay connected and add passages", "[props][maze]") {
  for (const char* g : kMazes)
    for (std::uint64_t seed = 0; seed < 10; ++seed) {
      Doc d = run(g, seed, R"({"w":21,"h":15,"braid":100})");
      auto t = d.layer();
      int floor = static_cast<int>(std::count(t.begin(), t.end(), 1u));
      CHECK(d.stat("passages") == 70 - 1 + d.stat("braided"));
      CHECK(swt::flood(t, 21, 15, 22, [](std::uint32_t v) { return v == 1; }) == floor);
    }
}

TEST_CASE("cave keeps a single 4-connected region", "[props][cave]") {
  for (std::uint64_t seed = 0; seed < kSeeds; ++seed) {
    Doc d = run("cave.cellular", seed, R"({"w":40,"h":30})");
    REQUIRE(d.status == sw::Status::ok);
    auto t = d.layer();
    int floor = static_cast<int>(std::count(t.begin(), t.end(), 1u));
    CHECK(floor == d.stat("floor"));
    CHECK(floor == d.stat("largest_region"));
    if (floor == 0) continue;
    const auto& m = d.at("markers").arr.at(0);
    int start = static_cast<int>(m.find("y")->i * 40 + m.find("x")->i);
    CHECK(swt::flood(t, 40, 30, start, [](std::uint32_t v) { return v == 1; }) == floor);
    for (int x = 0; x < 40; ++x) CHECK((t[static_cast<std::size_t>(x)] == 0 && t[static_cast<std::size_t>(29 * 40 + x)] == 0));
  }
}

TEST_CASE("td route: simple path within length and turn limits", "[props][td]") {
  int ok = 0;
  for (std::uint64_t seed = 0; seed < kSeeds; ++seed) {
    Doc d = run("path.td_route", seed, R"({"w":20,"h":14,"min_len":15,"max_len":120,"max_turns":10})");
    if (d.status == sw::Status::contradiction) continue;
    ++ok;
    const int w = 20, h = 14;
    auto t = d.layer();
    const auto& mk = d.at("markers").arr;
    int s = static_cast<int>(mk[0].find("y")->i * w + mk[0].find("x")->i);
    int g = static_cast<int>(mk[1].find("y")->i * w + mk[1].find("x")->i);
    auto onp = [&](int x, int y) { return x >= 0 && y >= 0 && x < w && y < h && t[static_cast<std::size_t>(y * w + x)] == 1; };
    int len = 0;
    for (int c = 0; c < w * h; ++c) {
      if (t[static_cast<std::size_t>(c)] != 1) continue;
      ++len;
      int x = c % w, y = c / w;
      int deg = onp(x, y - 1) + onp(x + 1, y) + onp(x, y + 1) + onp(x - 1, y);
      CHECK(deg == ((c == s || c == g) ? 1 : 2));  // no self-touching
    }
    CHECK(len == d.stat("length"));
    CHECK(len >= 15);
    CHECK(len <= 120);
    // Walk from the spawn and count turns.
    int prev = -1, cur = s, pd = -1, turns = 0, steps = 1;
    const int dx[4] = {0, 1, 0, -1}, dy[4] = {-1, 0, 1, 0};
    while (cur != g) {
      int next = -1, nd = -1;
      for (int dd = 0; dd < 4; ++dd) {
        int nx = cur % w + dx[dd], ny = cur / w + dy[dd];
        if (onp(nx, ny) && ny * w + nx != prev) { next = ny * w + nx; nd = dd; }
      }
      REQUIRE(next >= 0);
      if (pd != -1 && nd != pd) ++turns;
      pd = nd;
      prev = cur;
      cur = next;
      ++steps;
    }
    CHECK(steps == len);
    CHECK(turns == d.stat("turns"));
    CHECK(turns <= 10);
  }
  CHECK(ok > kSeeds / 2);
}

TEST_CASE("td route with branches is connected", "[props][td]") {
  for (std::uint64_t seed = 0; seed < 20; ++seed) {
    Doc d = run("path.td_route", seed, R"({"w":24,"h":20,"spawns":3,"max_turns":40,"buildable_ratio":0})");
    if (d.status != sw::Status::ok) continue;
    auto t = d.layer();
    int n = static_cast<int>(std::count(t.begin(), t.end(), 1u));
    CHECK(n == d.stat("length") + d.stat("branch_cells"));
    const auto& mk = d.at("markers").arr;
    int s = static_cast<int>(mk[0].find("y")->i * 24 + mk[0].find("x")->i);
    CHECK(swt::flood(t, 24, 20, s, [](std::uint32_t v) { return v == 1; }) == n);
  }
}

TEST_CASE("bsp rooms do not overlap and are all connected", "[props][bsp]") {
  for (const char* corridor : {"L", "straight"})
    for (std::uint64_t seed = 0; seed < kSeeds; ++seed) {
      Doc d = run("dungeon.bsp", seed, std::string(R"({"w":60,"h":44,"corridor":")") + corridor + "\"}");
      REQUIRE(d.status == sw::Status::ok);
      const auto& nodes = d.at("graph").find("nodes")->arr;
      auto t = d.layer();
      for (std::size_t i = 0; i < nodes.size(); ++i) {
        auto x = nodes[i].find("x")->i, y = nodes[i].find("y")->i, w = nodes[i].find("w")->i, h = nodes[i].find("h")->i;
        for (std::size_t j = i + 1; j < nodes.size(); ++j) {
          auto x2 = nodes[j].find("x")->i, y2 = nodes[j].find("y")->i, w2 = nodes[j].find("w")->i, h2 = nodes[j].find("h")->i;
          CHECK_FALSE((x < x2 + w2 && x2 < x + w && y < y2 + h2 && y2 < y + h));
        }
        for (auto yy = y; yy < y + h; ++yy)
          for (auto xx = x; xx < x + w; ++xx) CHECK(t[static_cast<std::size_t>(yy * 60 + xx)] == 1);
      }
      CHECK(d.at("graph").find("edges")->arr.size() + 1 == nodes.size());
      int floor = static_cast<int>(std::count(t.begin(), t.end(), 1u));
      CHECK(floor == d.stat("floor"));
      int start = static_cast<int>(nodes[0].find("y")->i * 60 + nodes[0].find("x")->i);
      CHECK(swt::flood(t, 60, 44, start, [](std::uint32_t v) { return v == 1; }) == floor);
    }
}

TEST_CASE("dungeon graph: boss is farthest, key reachable without the boss", "[props][graph]") {
  int ok = 0;
  for (std::uint64_t seed = 0; seed < kSeeds; ++seed) {
    Doc d = run("dungeon.graph", seed, R"({"rooms":16,"w":80,"h":80})");
    if (d.status != sw::Status::ok) continue;
    ++ok;
    const auto& nodes = d.at("graph").find("nodes")->arr;
    int n = static_cast<int>(nodes.size()), start = -1, boss = -1, key = -1;
    for (int i = 0; i < n; ++i)
      for (const auto& tg : nodes[static_cast<std::size_t>(i)].find("tags")->arr) {
        if (tg.s == "start") start = i;
        if (tg.s == "boss") boss = i;
        if (tg.s == "key") key = i;
      }
    REQUIRE((start >= 0 && boss >= 0 && key >= 0));
    std::vector<std::vector<int>> adj(static_cast<std::size_t>(n));
    for (const auto& e : d.at("graph").find("edges")->arr) {
      auto a = static_cast<int>(e.find("a")->i), b = static_cast<int>(e.find("b")->i);
      CHECK(a < b);
      CHECK(e.find("locked")->b == (a == boss || b == boss));
      adj[static_cast<std::size_t>(a)].push_back(b);
      adj[static_cast<std::size_t>(b)].push_back(a);
    }
    auto bfs = [&](int src, int blocked) {
      std::vector<int> dist(static_cast<std::size_t>(n), -1), q{src};
      dist[static_cast<std::size_t>(src)] = 0;
      for (std::size_t i = 0; i < q.size(); ++i)
        for (int m : adj[static_cast<std::size_t>(q[i])])
          if (m != blocked && dist[static_cast<std::size_t>(m)] < 0) {
            dist[static_cast<std::size_t>(m)] = dist[static_cast<std::size_t>(q[i])] + 1;
            q.push_back(m);
          }
      return dist;
    };
    auto dist = bfs(start, -1);
    CHECK(*std::min_element(dist.begin(), dist.end()) >= 0);  // MST keeps it connected
    CHECK(dist[static_cast<std::size_t>(boss)] == *std::max_element(dist.begin(), dist.end()));
    CHECK(dist[static_cast<std::size_t>(boss)] == d.stat("boss_distance"));
    CHECK(bfs(start, boss)[static_cast<std::size_t>(key)] >= 0);
    CHECK(d.stat("mst_edges") == n - 1);
  }
  CHECK(ok > kSeeds / 2);
}

TEST_CASE("wfc: every neighbour pair matches sockets", "[props][wfc]") {
  for (const char* ts : {"paths", "pipes", "dungeon"})
    for (std::uint64_t seed = 0; seed < 20; ++seed) {
      Doc d = run("wfc.tiled", seed, std::string(R"({"w":16,"h":12,"tileset":")") + ts + "\"}");
      if (d.status != sw::Status::ok) continue;
      const sw::Tileset* set = sw::builtin_tileset(ts);
      auto t = d.layer();
      for (int y = 0; y < 12; ++y)
        for (int x = 0; x < 16; ++x) {
          const auto& a = set->tiles[t[static_cast<std::size_t>(y * 16 + x)]];
          if (x + 1 < 16) CHECK(a.sockets[1] == set->tiles[t[static_cast<std::size_t>(y * 16 + x + 1)]].sockets[3]);
          if (y + 1 < 12) CHECK(a.sockets[2] == set->tiles[t[static_cast<std::size_t>((y + 1) * 16 + x)]].sockets[0]);
        }
      std::set<std::uint32_t> distinct(t.begin(), t.end());
      CHECK(static_cast<std::int64_t>(distinct.size()) == d.stat("distinct_tiles"));
    }
}

TEST_CASE("floorplan: every room has a door to the hall; windows only on exterior edges", "[props][building]") {
  for (const char* side : {"N", "E", "S", "W"})
    for (std::uint64_t seed = 0; seed < 15; ++seed) {
      Doc d = run("building.floorplan", seed, std::string(R"({"w":10,"h":9,"floors":3,"entrance_side":")") + side + "\"}");
      if (d.status != sw::Status::ok) continue;
      const int w = 10, h = 9;
      std::vector<std::vector<std::uint32_t>> labels{d.layer("tiles"), d.layer("floor1"), d.layer("floor2")};
      std::set<std::uint32_t> rooms_with_door;
      std::int64_t windows = 0;
      for (const auto& p : d.at("placements").arr) {
        const std::string& m = p.find("module")->s;
        auto x = static_cast<int>(p.find("x")->i), y = static_cast<int>(p.find("y")->i);
        auto f = static_cast<int>(p.find("floor")->i), rot = static_cast<int>(p.find("rot")->i);
        if (m == "wall_window") {
          ++windows;
          CHECK(((rot == 0 && y == 0) || (rot == 1 && x == w - 1) || (rot == 2 && y == h - 1) || (rot == 3 && x == 0)));
        }
        if (m == "door" && f < 3) {
          bool exterior = (rot == 0 && y == 0) || (rot == 1 && x == w - 1) || (rot == 2 && y == h - 1) || (rot == 3 && x == 0);
          if (exterior) continue;
          int nx = x + (rot == 1), ny = y + (rot == 2);
          auto a = labels[static_cast<std::size_t>(f)][static_cast<std::size_t>(y * w + x)];
          auto b = labels[static_cast<std::size_t>(f)][static_cast<std::size_t>(ny * w + nx)];
          bool ac = a == 0 || a == 255, bc = b == 0 || b == 255;
          CHECK(ac != bc);  // room <-> circulation
          rooms_with_door.insert(ac ? b : a);
        }
      }
      CHECK(windows == d.stat("windows"));
      CHECK(static_cast<std::int64_t>(rooms_with_door.size()) == d.stat("rooms"));
      // Hall nodes: the hall strip is circulation/stairs on every floor.
      for (const auto& nd : d.at("graph").find("nodes")->arr) {
        if (nd.find("id")->i < 100) continue;
        const auto& lb = labels[static_cast<std::size_t>(nd.find("floor")->i)];
        for (auto y = nd.find("y")->i; y < nd.find("y")->i + nd.find("h")->i; ++y)
          for (auto x = nd.find("x")->i; x < nd.find("x")->i + nd.find("w")->i; ++x) {
            auto v = lb[static_cast<std::size_t>(y * w + x)];
            CHECK((v == 0 || v == 255));
          }
      }
    }
}

TEST_CASE("generation is deterministic and never throws on garbage", "[props]") {
  for (const char* g : kMazes) CHECK(run(g, 9).text == run(g, 9).text);
  for (std::string s : {std::string("\0", 1), std::string(100, '['), std::string("{\"a\":\"\xff\"}"), std::string("{\"schema\":")})
    CHECK(sw::generate(s).status == sw::Status::invalid_params);
}
