// pgk: command-line front end of the Seedworks C++ core (contract: spec/cli-help.txt).
#include <algorithm>
#include <atomic>
#include <chrono>
#include <cstdio>
#include <cstdlib>
#include <cstring>
#include <fstream>
#include <iterator>
#include <new>
#include <sstream>
#include <string>
#include <vector>

#if defined(_WIN32)
#include <fcntl.h>
#include <io.h>
#endif

#include "encode.hpp"
#include "json.hpp"
#include "seedworks/seedworks.hpp"

// ---- allocation counter (bench: bytes_allocated_per_run) ----
static std::atomic<unsigned long long> g_alloc_bytes{0};

void* operator new(std::size_t n) {
  g_alloc_bytes.fetch_add(n, std::memory_order_relaxed);
  if (void* p = std::malloc(n == 0 ? 1 : n)) return p;
  throw std::bad_alloc();
}
void* operator new[](std::size_t n) {
  g_alloc_bytes.fetch_add(n, std::memory_order_relaxed);
  if (void* p = std::malloc(n == 0 ? 1 : n)) return p;
  throw std::bad_alloc();
}
void* operator new(std::size_t n, const std::nothrow_t&) noexcept {
  g_alloc_bytes.fetch_add(n, std::memory_order_relaxed);
  return std::malloc(n == 0 ? 1 : n);
}
void* operator new[](std::size_t n, const std::nothrow_t&) noexcept {
  g_alloc_bytes.fetch_add(n, std::memory_order_relaxed);
  return std::malloc(n == 0 ? 1 : n);
}
void operator delete(void* p) noexcept { std::free(p); }
void operator delete[](void* p) noexcept { std::free(p); }
void operator delete(void* p, std::size_t) noexcept { std::free(p); }
void operator delete[](void* p, std::size_t) noexcept { std::free(p); }

namespace {

constexpr const char* kHelp =
#include "cli_help.inc"
    ;

int usage(const std::string& msg) {
  std::fprintf(stderr, "error: %s\n", msg.c_str());
  std::fputs(kHelp, stderr);
  return 2;
}

int usage_short(const std::string& msg) {
  std::fprintf(stderr, "error: %s\n", msg.c_str());
  return 2;
}

bool read_file(const std::string& path, std::string& out) {
  std::ifstream f(path, std::ios::binary);
  if (!f) return false;
  out.assign(std::istreambuf_iterator<char>(f), std::istreambuf_iterator<char>());
  return !f.bad();
}

bool write_file(const std::string& path, const std::string& data) {
  std::ofstream f(path, std::ios::binary | std::ios::trunc);
  if (!f) return false;
  f.write(data.data(), static_cast<std::streamsize>(data.size()));
  return static_cast<bool>(f);
}

void write_stdout(const std::string& s) { std::fwrite(s.data(), 1, s.size(), stdout); }

int exit_for(sw::Status s) {
  switch (s) {
    case sw::Status::ok: return 0;
    case sw::Status::contradiction: return 3;
    default: return 4;
  }
}

int cmd_gen(const std::vector<std::string>& a) {
  std::string file, out_path, generator, seed;
  bool have_gen = false, have_seed = false;
  std::vector<std::pair<std::string, std::string>> params;
  for (std::size_t i = 0; i < a.size(); ++i) {
    const std::string& x = a[i];
    auto need = [&](const char* what) -> const std::string* {
      if (i + 1 >= a.size()) return nullptr;
      (void)what;
      return &a[++i];
    };
    if (x == "-o") {
      auto v = need("-o");
      if (!v) return usage_short("-o needs a path");
      out_path = *v;
    } else if (x == "--generator") {
      auto v = need("--generator");
      if (!v) return usage_short("--generator needs an id");
      generator = *v;
      have_gen = true;
    } else if (x == "--seed") {
      auto v = need("--seed");
      if (!v) return usage_short("--seed needs a value");
      seed = *v;
      have_seed = true;
    } else if (x == "--param") {
      auto v = need("--param");
      if (!v || v->find('=') == std::string::npos || v->front() == '=') return usage_short("--param needs key=value");
      auto eq = v->find('=');
      params.emplace_back(v->substr(0, eq), v->substr(eq + 1));
    } else if (x.size() > 1 && x[0] == '-') {
      return usage_short("unknown option '" + x + "'");
    } else if (file.empty()) {
      file = x;
    } else {
      return usage_short("unexpected argument '" + x + "'");
    }
  }
  std::string request;
  if (!file.empty()) {
    if (have_gen || have_seed || !params.empty()) return usage_short("gen takes a file or flags, not both");
    if (!read_file(file, request)) {
      std::fprintf(stderr, "error: cannot read %s\n", file.c_str());
      return 1;
    }
  } else {
    if (!have_gen || !have_seed) return usage_short("gen needs <request.json> or --generator and --seed");
    using sw::json::Value;
    Value req = Value::object();
    req.set("schema", Value::string(std::string(sw::kRequestSchema)));
    req.set("generator", Value::string(generator));
    req.set("seed", Value::string(seed));
    Value p = Value::object();
    for (auto& [k, v] : params) {
      Value pv;
      std::string probe;
      // JSON made of integers, strings, booleans, null, arrays and objects only; else a string.
      if (sw::json::parse(v, pv) != sw::json::ParseError::none || !sw::json::write_canonical(pv, probe))
        pv = Value::string(v);
      bool replaced = false;
      for (auto& m : p.obj)
        if (m.key == k) { m.value = pv; replaced = true; }
      if (!replaced) p.set(k, pv);
    }
    req.set("params", std::move(p));
    sw::json::write_canonical(req, request);
  }
  sw::Result r = sw::generate(request);
  std::string text = r.json + "\n";
  if (!out_path.empty()) {
    if (!write_file(out_path, text)) {
      std::fprintf(stderr, "error: cannot write %s\n", out_path.c_str());
      return 1;
    }
  } else {
    write_stdout(text);
  }
  return exit_for(r.status);
}

int cmd_hash(const std::vector<std::string>& a) {
  if (a.size() != 1) return usage_short("hash needs <result.json>");
  std::string text;
  if (!read_file(a[0], text)) {
    std::fprintf(stderr, "error: cannot read %s\n", a[0].c_str());
    return 1;
  }
  std::string h = sw::hash_canonical(text);
  if (h.empty()) {
    std::fprintf(stderr, "error: cannot hash %s: not strict JSON with integer numbers only\n", a[0].c_str());
    return 1;
  }
  write_stdout(h + "\n");
  return 0;
}

template <class F>
void for_each_line(const std::string& text, F&& f) {
  std::size_t pos = 0;
  while (pos <= text.size()) {
    std::size_t nl = text.find('\n', pos);
    std::size_t end = nl == std::string::npos ? text.size() : nl;
    std::string_view line(text.data() + pos, end - pos);
    if (!line.empty() && line.back() == '\r') line.remove_suffix(1);
    if (!line.empty()) f(line);
    if (nl == std::string::npos) break;
    pos = nl + 1;
  }
}

int cmd_hashes(const std::vector<std::string>& a) {
  if (a.size() != 1) return usage_short("hashes needs <requests.jsonl>");
  std::string text;
  if (!read_file(a[0], text)) {
    std::fprintf(stderr, "error: cannot read %s\n", a[0].c_str());
    return 1;
  }
  std::string out;
  for_each_line(text, [&](std::string_view line) {
    sw::Result r = sw::generate(line);
    out += sw::sha256_hex(r.json);
    out.push_back(' ');
    out += sw::status_name(r.status);
    out.push_back('\n');
    if (out.size() > (1u << 16)) { write_stdout(out); out.clear(); }
  });
  write_stdout(out);
  return 0;
}

int cmd_check(const std::vector<std::string>& a) {
  if (a.size() != 1) return usage_short("check needs <fixtures-dir>");
  std::string path = a[0] + "/golden.jsonl", text;
  if (!read_file(path, text)) {
    std::fprintf(stderr, "error: cannot read %s\n", path.c_str());
    return 1;
  }
  int total = 0, passed = 0;
  for_each_line(text, [&](std::string_view line) {
    ++total;
    sw::json::Value v;
    std::string id = "?";
    if (sw::json::parse(line, v) != sw::json::ParseError::none || !v.is_object()) {
      std::fprintf(stderr, "FAIL line %d: not a JSON object\n", total);
      return;
    }
    if (const auto* x = v.find("id"); x && x->is_string()) id = x->s;
    const auto* req = v.find("request");
    const auto* hash = v.find("hash");
    std::string canon;
    if (!req || !hash || !hash->is_string() || !sw::json::write_canonical(*req, canon)) {
      std::fprintf(stderr, "FAIL %s: malformed fixture\n", id.c_str());
      return;
    }
    sw::Result r = sw::generate(canon);
    std::string got = sw::sha256_hex(r.json);
    if (got == hash->s) {
      ++passed;
    } else {
      std::fprintf(stderr, "FAIL %s: expected %s got %s (%s)\n", id.c_str(), hash->s.c_str(), got.c_str(),
                   std::string(sw::status_name(r.status)).c_str());
    }
  });
  std::printf("golden: %d/%d passed\n", passed, total);
  return passed == total ? 0 : 1;
}

// ---- PNG writer (stored deflate) ----
std::uint32_t crc32(const std::uint8_t* p, std::size_t n, std::uint32_t c = 0xFFFFFFFFu) {
  static std::uint32_t table[256];
  static bool init = false;
  if (!init) {
    for (std::uint32_t i = 0; i < 256; ++i) {
      std::uint32_t k = i;
      for (int j = 0; j < 8; ++j) k = (k & 1) ? 0xEDB88320u ^ (k >> 1) : k >> 1;
      table[i] = k;
    }
    init = true;
  }
  for (std::size_t i = 0; i < n; ++i) c = table[(c ^ p[i]) & 0xFF] ^ (c >> 8);
  return c;
}

void put32(std::vector<std::uint8_t>& v, std::uint32_t x) {
  v.push_back(static_cast<std::uint8_t>(x >> 24));
  v.push_back(static_cast<std::uint8_t>(x >> 16));
  v.push_back(static_cast<std::uint8_t>(x >> 8));
  v.push_back(static_cast<std::uint8_t>(x));
}

void chunk(std::vector<std::uint8_t>& png, const char* type, const std::vector<std::uint8_t>& data) {
  put32(png, static_cast<std::uint32_t>(data.size()));
  std::size_t start = png.size();
  png.insert(png.end(), type, type + 4);
  png.insert(png.end(), data.begin(), data.end());
  put32(png, crc32(png.data() + start, png.size() - start) ^ 0xFFFFFFFFu);
}

std::vector<std::uint8_t> encode_png(int w, int h, const std::vector<std::uint8_t>& rgb) {
  std::vector<std::uint8_t> raw;
  raw.reserve(static_cast<std::size_t>(h) * (static_cast<std::size_t>(w) * 3 + 1));
  for (int y = 0; y < h; ++y) {
    raw.push_back(0);
    raw.insert(raw.end(), rgb.begin() + static_cast<std::ptrdiff_t>(y) * w * 3,
               rgb.begin() + static_cast<std::ptrdiff_t>(y + 1) * w * 3);
  }
  std::vector<std::uint8_t> z{0x78, 0x01};
  std::size_t pos = 0;
  do {
    std::size_t len = std::min<std::size_t>(65535, raw.size() - pos);
    bool last = pos + len == raw.size();
    z.push_back(last ? 1 : 0);
    z.push_back(static_cast<std::uint8_t>(len));
    z.push_back(static_cast<std::uint8_t>(len >> 8));
    z.push_back(static_cast<std::uint8_t>(~len));
    z.push_back(static_cast<std::uint8_t>(~len >> 8));
    z.insert(z.end(), raw.begin() + static_cast<std::ptrdiff_t>(pos), raw.begin() + static_cast<std::ptrdiff_t>(pos + len));
    pos += len;
  } while (pos < raw.size());
  std::uint32_t s1 = 1, s2 = 0;
  for (auto b : raw) {
    s1 = (s1 + b) % 65521;
    s2 = (s2 + s1) % 65521;
  }
  put32(z, (s2 << 16) | s1);
  std::vector<std::uint8_t> png{0x89, 'P', 'N', 'G', '\r', '\n', 0x1A, '\n'};
  std::vector<std::uint8_t> ihdr;
  put32(ihdr, static_cast<std::uint32_t>(w));
  put32(ihdr, static_cast<std::uint32_t>(h));
  ihdr.insert(ihdr.end(), {8, 2, 0, 0, 0});
  chunk(png, "IHDR", ihdr);
  chunk(png, "IDAT", z);
  chunk(png, "IEND", {});
  return png;
}

int cmd_render(const std::vector<std::string>& a) {
  std::string in, out;
  int scale = 4;
  for (std::size_t i = 0; i < a.size(); ++i) {
    if (a[i] == "-o" && i + 1 < a.size()) out = a[++i];
    else if (a[i] == "--scale" && i + 1 < a.size()) {
      const std::string& s = a[++i];
      char* end = nullptr;
      long v = std::strtol(s.c_str(), &end, 10);
      if (s.empty() || *end != '\0' || v < 1 || v > 16) return usage_short("--scale needs 1-16");
      scale = static_cast<int>(v);
    } else if (in.empty() && !(a[i].size() > 1 && a[i][0] == '-')) in = a[i];
    else return usage_short("unexpected argument '" + a[i] + "'");
  }
  if (in.empty() || out.empty()) return usage_short("render needs <result.json> -o <out.png>");
  std::string text;
  if (!read_file(in, text)) {
    std::fprintf(stderr, "error: cannot read %s\n", in.c_str());
    return 1;
  }
  sw::json::Value v;
  if (sw::json::parse(text, v) != sw::json::ParseError::none || !v.is_object()) {
    std::fprintf(stderr, "error: %s is not a JSON object\n", in.c_str());
    return 1;
  }
  const auto* grid = v.find("grid");
  const sw::json::Value *gw = grid && grid->is_object() ? grid->find("w") : nullptr,
                        *gh = grid && grid->is_object() ? grid->find("h") : nullptr;
  const sw::json::Value* layers = grid && grid->is_object() ? grid->find("layers") : nullptr;
  const sw::json::Value* tiles = layers && layers->is_object() ? layers->find("tiles") : nullptr;
  const sw::json::Value* enc = tiles && tiles->is_object() ? tiles->find("encoding") : nullptr;
  const sw::json::Value* data = tiles && tiles->is_object() ? tiles->find("data") : nullptr;
  std::vector<std::uint32_t> cells;
  if (!gw || !gh || !gw->is_integer() || !gh->is_integer() || !enc || !data || !enc->is_string() || !data->is_string() ||
      gw->i < 1 || gh->i < 1 || gw->i > 1025 || gh->i > 1025 || !sw::rle_decode(enc->s, data->s, cells) ||
      cells.size() != static_cast<std::size_t>(gw->i * gh->i)) {
    std::fprintf(stderr, "error: %s has no decodable grid.layers.tiles\n", in.c_str());
    return 1;
  }
  static constexpr std::uint32_t kPalette[16] = {0x1E1E24, 0xE8E4D8, 0xC9A227, 0x4F86C6, 0x2F6B3A, 0x8C5A3C,
                                                 0x9B4F96, 0xD1495B, 0x3FA7A2, 0x6C757D, 0xF2C14E, 0x5B8E7D,
                                                 0xBC4B51, 0x8AB0AB, 0x3E4E50, 0xF4F1DE};
  int W = static_cast<int>(gw->i) * scale, H = static_cast<int>(gh->i) * scale;
  std::vector<std::uint8_t> rgb(static_cast<std::size_t>(W) * H * 3);
  for (int y = 0; y < H; ++y)
    for (int x = 0; x < W; ++x) {
      std::uint32_t val = cells[static_cast<std::size_t>(y / scale) * static_cast<std::size_t>(gw->i) + static_cast<std::size_t>(x / scale)];
      std::uint32_t c = val == 255 ? 0xFFFFFF : kPalette[val % 16];
      std::size_t o = (static_cast<std::size_t>(y) * W + x) * 3;
      rgb[o] = static_cast<std::uint8_t>(c >> 16);
      rgb[o + 1] = static_cast<std::uint8_t>(c >> 8);
      rgb[o + 2] = static_cast<std::uint8_t>(c);
    }
  auto png = encode_png(W, H, rgb);
  if (!write_file(out, std::string(png.begin(), png.end()))) {
    std::fprintf(stderr, "error: cannot write %s\n", out.c_str());
    return 1;
  }
  std::printf("wrote %s (%dx%d)\n", out.c_str(), W, H);
  return 0;
}

int cmd_bench(const std::vector<std::string>& a) {
  std::string id;
  long size = -1, iterations = -1;
  for (std::size_t i = 0; i < a.size(); ++i) {
    auto num = [&](long& dst) {
      if (i + 1 >= a.size()) return false;
      const std::string& s = a[++i];
      char* end = nullptr;
      dst = std::strtol(s.c_str(), &end, 10);
      return !s.empty() && *end == '\0' && dst >= 1;
    };
    if (a[i] == "--generator" && i + 1 < a.size()) id = a[++i];
    else if (a[i] == "--size") { if (!num(size)) return usage_short("--size needs a positive integer"); }
    else if (a[i] == "--iterations") { if (!num(iterations)) return usage_short("--iterations needs a positive integer"); }
    else return usage_short("unexpected argument '" + a[i] + "'");
  }
  if (std::find(sw::kGeneratorIds.begin(), sw::kGeneratorIds.end(), id) == sw::kGeneratorIds.end())
    return usage_short("bench needs --generator <id>");
  long maxs = 1025;
  if (id == "path.td_route" || id == "wfc.tiled") maxs = 128;
  else if (id == "building.floorplan") maxs = 32;
  else if (id == "dungeon.bsp") maxs = 513;
  else if (id == "dungeon.graph") maxs = 512;
  long s = size < 0 ? 64 : size;
  s = std::clamp(s, 16L, maxs);
  if (id.starts_with("maze.") && s % 2 == 0) s -= 1;
  std::string extra;
  if (id == "path.td_route") extra = ",\"min_len\":2,\"max_len\":" + std::to_string(s * s / 2);
  else if (id == "dungeon.graph") extra = ",\"rooms\":24";
  else if (id == "building.floorplan") extra = ",\"floors\":4";
  auto request = [&](unsigned long long seed) {
    return "{\"schema\":\"procgen-request.v1\",\"generator\":\"" + id + "\",\"seed\":\"" + std::to_string(seed) +
           "\",\"params\":{\"w\":" + std::to_string(s) + ",\"h\":" + std::to_string(s) + extra + "}}";
  };
  long iters = iterations > 0 ? iterations : (s * s > 100000 ? 7 : 31);
  sw::Result last = sw::generate(request(42));  // warm-up
  std::vector<double> ns;
  unsigned long long bytes = 0;
  for (long i = 0; i < iters; ++i) {
    std::string req = request(static_cast<unsigned long long>(i));
    unsigned long long b0 = g_alloc_bytes.load();
    auto t0 = std::chrono::steady_clock::now();
    last = sw::generate(req);
    auto t1 = std::chrono::steady_clock::now();
    bytes = g_alloc_bytes.load() - b0;
    ns.push_back(static_cast<double>(std::chrono::duration_cast<std::chrono::nanoseconds>(t1 - t0).count()));
  }
  std::vector<double> sorted = ns;
  std::sort(sorted.begin(), sorted.end());
  double median = sorted[sorted.size() / 2];
  std::size_t p95i = std::min(sorted.size() - 1, static_cast<std::size_t>((sorted.size() * 95 + 99) / 100) - 1);
  double p95 = sorted[p95i];
  double cells = static_cast<double>(s) * static_cast<double>(s);
  char buf[512];
  std::snprintf(buf, sizeof buf,
                "{\"impl\":\"cpp\",\"generator\":\"%s\",\"w\":%ld,\"h\":%ld,\"iterations\":%ld,\"ns_per_cell_median\":%.2f,"
                "\"ns_per_cell_p95\":%.2f,\"ms_median\":%.3f,\"bytes_allocated_per_run\":%llu,\"last_status\":\"%s\"}\n",
                id.c_str(), s, s, iters, median / cells, p95 / cells, median / 1e6, bytes,
                std::string(sw::status_name(last.status)).c_str());
  std::fputs(buf, stdout);
  return 0;
}

}  // namespace

int main(int argc, char** argv) {
#if defined(_WIN32)
  _setmode(_fileno(stdout), _O_BINARY);
  _setmode(_fileno(stderr), _O_BINARY);
#endif
  std::vector<std::string> args(argv + 1, argv + argc);
  if (args.empty()) {
    std::fputs(kHelp, stderr);
    return 2;
  }
  const std::string cmd = args[0];
  std::vector<std::string> rest(args.begin() + 1, args.end());
  if (cmd == "--help" || cmd == "-h" || cmd == "help") {
    std::fputs(kHelp, stdout);
    return 0;
  }
  if (cmd == "--version") {
    std::printf("pgk %s (cpp, spec %s)\n", std::string(sw::kLibraryVersion).c_str(), std::string(sw::kSpecVersion).c_str());
    return 0;
  }
  if (cmd == "list") {
    for (auto id : sw::kGeneratorIds) std::printf("%.*s\n", static_cast<int>(id.size()), id.data());
    return 0;
  }
  if (cmd == "gen") return cmd_gen(rest);
  if (cmd == "hash") return cmd_hash(rest);
  if (cmd == "hashes") return cmd_hashes(rest);
  if (cmd == "check") return cmd_check(rest);
  if (cmd == "render") return cmd_render(rest);
  if (cmd == "bench") return cmd_bench(rest);
  return usage("unknown command '" + cmd + "'");
}
