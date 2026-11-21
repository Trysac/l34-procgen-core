// Request handling (spec 2) and result envelope (spec 3).
#include <algorithm>

#include "encode.hpp"
#include "gen_common.hpp"

namespace sw {

namespace gen {

std::int64_t Params::integer(std::string_view key, std::int64_t def, std::int64_t lo, std::int64_t hi) {
  declare(key);
  const Value* v = p_.find(key);
  if (v == nullptr) return def;
  if (!v->is_integer()) { error(key, "type"); return def; }
  if (v->i < lo || v->i > hi) { error(key, "range"); return def; }
  return v->i;
}

std::string Params::enumeration(std::string_view key, std::string_view def,
                                std::initializer_list<std::string_view> options) {
  declare(key);
  const Value* v = p_.find(key);
  if (v == nullptr) return std::string(def);
  if (!v->is_string()) { error(key, "type"); return std::string(def); }
  for (auto o : options)
    if (v->s == o) return v->s;
  error(key, "invalid");
  return std::string(def);
}

const Value* Params::raw(std::string_view key) {
  declare(key);
  return p_.find(key);
}

bool Params::ok(std::string_view key) const {
  return std::find(bad_.begin(), bad_.end(), key) == bad_.end();
}

void Params::finish() {
  for (const auto& m : p_.obj)
    if (std::find(declared_.begin(), declared_.end(), m.key) == declared_.end()) e_.add(m.key, "unknown");
}

Value make_layer_u8(std::span<const std::uint8_t> cells) {
  Value l = Value::object();
  l.set("encoding", S("u8-rle-base64"));
  l.set("data", S(rle_u8_base64(cells)));
  return l;
}

Value make_layer_u16(std::span<const std::uint16_t> cells) {
  Value l = Value::object();
  l.set("encoding", S("u16le-rle-base64"));
  l.set("data", S(rle_u16_base64(cells)));
  return l;
}

Value make_grid(int w, int h, Value legend, Value layers) {
  Value g = Value::object();
  g.set("w", I(w));
  g.set("h", I(h));
  g.set("legend", std::move(legend));
  g.set("layers", std::move(layers));
  return g;
}

Value legend(std::initializer_list<std::pair<std::string_view, std::string_view>> entries) {
  Value l = Value::object();
  for (auto& [k, v] : entries) l.set(std::string(k), S(std::string(v)));
  return l;
}

void add_marker(Output& out, std::string_view kind, std::int64_t x, std::int64_t y) {
  Value m = Value::object();
  m.set("kind", S(std::string(kind)));
  m.set("x", I(x));
  m.set("y", I(y));
  out.markers.push(std::move(m));
}

Value node(std::int64_t id, std::int64_t x, std::int64_t y, std::int64_t w, std::int64_t h,
           std::int64_t floor, std::vector<std::string> tags) {
  std::sort(tags.begin(), tags.end());
  Value n = Value::object();
  n.set("id", I(id));
  n.set("x", I(x));
  n.set("y", I(y));
  n.set("w", I(w));
  n.set("h", I(h));
  n.set("floor", I(floor));
  Value t = Value::array();
  for (auto& s : tags) t.push(S(std::move(s)));
  n.set("tags", std::move(t));
  return n;
}

}  // namespace gen

namespace {

using gen::Value;

bool parse_seed(const Value* v, std::uint64_t& seed) {
  if (v == nullptr || !v->is_string()) return false;
  const std::string& s = v->s;
  if (s.empty() || s.size() > 20) return false;
  if (s[0] == '0' && s.size() != 1) return false;
  std::uint64_t acc = 0;
  for (char c : s) {
    if (c < '0' || c > '9') return false;
    auto d = static_cast<std::uint64_t>(c - '0');
    if (acc > (UINT64_MAX - d) / 10) return false;
    acc = acc * 10 + d;
  }
  seed = acc;
  return true;
}

std::string invalid_result(const Value* generator, const Value* seed, std::vector<gen::Error> errs) {
  std::sort(errs.begin(), errs.end(), [](const gen::Error& a, const gen::Error& b) {
    if (a.param != b.param) return a.param < b.param;
    return a.code < b.code;
  });
  errs.erase(std::unique(errs.begin(), errs.end(),
                         [](const gen::Error& a, const gen::Error& b) {
                           return a.param == b.param && a.code == b.code;
                         }),
             errs.end());
  Value r = Value::object();
  r.set("schema", gen::S(std::string(kResultSchema)));
  r.set("spec_version", gen::S(std::string(kSpecVersion)));
  r.set("generator", generator != nullptr && generator->is_string() ? *generator : Value::null());
  std::uint64_t sv;
  r.set("seed", parse_seed(seed, sv) ? *seed : Value::null());
  r.set("status", gen::S("invalid_params"));
  Value e = Value::array();
  for (auto& x : errs) {
    Value o = Value::object();
    o.set("param", gen::S(x.param));
    o.set("code", gen::S(x.code));
    e.push(std::move(o));
  }
  r.set("errors", std::move(e));
  std::string out;
  json::write_canonical(r, out);
  return out;
}

Result invalid_simple(std::string_view code) {
  return Result{Status::invalid_params, invalid_result(nullptr, nullptr, {gen::Error{"$", std::string(code)}})};
}

}  // namespace

std::string_view status_name(Status s) {
  switch (s) {
    case Status::ok: return "ok";
    case Status::contradiction: return "contradiction";
    case Status::invalid_params: return "invalid_params";
  }
  return "invalid_params";
}

Result generate(std::string_view request) {
  SW_TRY {
    if (request.size() > kMaxRequestBytes) return invalid_simple("too_large");
    Value root;
    switch (json::parse(request, root)) {
      case json::ParseError::none: break;
      case json::ParseError::depth: return invalid_simple("depth");
      case json::ParseError::duplicate_key: return invalid_simple("duplicate_key");
      default: return invalid_simple("json");
    }
    if (!root.is_object()) return invalid_simple("type");

    gen::Errors errs;
    const Value* schema = root.find("schema");
    const Value* generator = root.find("generator");
    const Value* seed = root.find("seed");
    const Value* params = root.find("params");
    if (schema == nullptr || !schema->is_string() || schema->s != kRequestSchema) errs.add("schema", "invalid");
    int gid = -1;
    if (generator != nullptr && generator->is_string())
      for (std::size_t k = 0; k < kGeneratorIds.size(); ++k)
        if (generator->s == kGeneratorIds[k]) gid = static_cast<int>(k);
    if (gid < 0) errs.add("generator", "unknown");
    std::uint64_t seed_value = 0;
    if (!parse_seed(seed, seed_value)) errs.add("seed", "invalid");
    Value empty = Value::object();
    if (params != nullptr && !params->is_object()) errs.add("params", "type");
    for (const auto& m : root.obj)
      if (m.key != "schema" && m.key != "generator" && m.key != "seed" && m.key != "params" && m.key != "algo_version")
        errs.add(m.key, "unknown");
    if (const Value* av = root.find("algo_version"); av != nullptr && !(av->is_string() && av->s == "1"))
      errs.add("algo_version", "invalid");

    gen::Output out;
    Pcg32 rng;
    if (gid >= 0) rng = make_stream(seed_value, kGeneratorIds[static_cast<std::size_t>(gid)]);
    if (gid >= 0 && (params == nullptr || params->is_object())) {
      const Value& p = params != nullptr ? *params : empty;
      gen::Errors perrs;
      std::string_view id = kGeneratorIds[static_cast<std::size_t>(gid)];
      // Validation always runs; generation only when the whole request is valid.
      perrs.validate_only = !errs.empty();
      if (id.starts_with("maze.")) gen::run_maze(id, p, rng, perrs, out);
      else if (id == "cave.cellular") gen::run_cave(p, rng, perrs, out);
      else if (id == "terrain.fbm") gen::run_terrain(p, rng, perrs, out);
      else if (id == "path.td_route") gen::run_td_route(p, rng, perrs, out);
      else if (id == "dungeon.bsp") gen::run_bsp(p, rng, perrs, out);
      else if (id == "dungeon.graph") gen::run_dungeon_graph(p, rng, perrs, out);
      else if (id == "wfc.tiled") gen::run_wfc(p, rng, perrs, out);
      else gen::run_building(p, rng, perrs, out);
      for (auto& e : perrs.list) errs.list.push_back(std::move(e));
    }
    if (!errs.empty()) return Result{Status::invalid_params, invalid_result(generator, seed, std::move(errs.list))};

    Value r = Value::object();
    r.set("schema", gen::S(std::string(kResultSchema)));
    r.set("spec_version", gen::S(std::string(kSpecVersion)));
    r.set("generator", *generator);
    r.set("seed", *seed);
    r.set("status", gen::S(std::string(status_name(out.status))));
    r.set("params", std::move(out.params));
    r.set("grid", out.status == Status::ok ? std::move(out.grid) : Value::null());
    Value graph = Value::object();
    graph.set("nodes", std::move(out.nodes));
    graph.set("edges", std::move(out.edges));
    r.set("graph", std::move(graph));
    r.set("placements", std::move(out.placements));
    r.set("markers", std::move(out.markers));
    r.set("stats", std::move(out.stats));
    std::string s;
    s.reserve(1024);
    json::write_canonical(r, s);
    return Result{out.status, std::move(s)};
  } SW_CATCH_ALL {
    // Resource exhaustion only; malformed input never throws.
    return invalid_simple("json");
  }
}

bool canonicalize(std::string_view text, std::string& out) {
  SW_TRY {
    json::Value v;
    if (json::parse(text, v) != json::ParseError::none) return false;
    out.clear();
    return json::write_canonical(v, out);
  } SW_CATCH_ALL {
    return false;
  }
}

std::string sha256_hex(std::string_view bytes) {
  static constexpr char hex[] = "0123456789abcdef";
  auto d = sha256(bytes);
  std::string s;
  for (auto b : d) {
    s.push_back(hex[b >> 4]);
    s.push_back(hex[b & 15]);
  }
  return s;
}

std::string hash_canonical(std::string_view json) {
  std::string c;
  if (!canonicalize(json, c)) return {};
  return sha256_hex(c);
}

}  // namespace sw
