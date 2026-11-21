// Shared generator plumbing: parameter validation, result assembly, grid helpers.
#pragma once

#include <cstdint>
#include <initializer_list>
#include <span>
#include <string>
#include <string_view>
#include <vector>

#include "json.hpp"
#include "rng.hpp"
#include "seedworks/seedworks.hpp"

// Exceptions are optional (the WASM build uses -fno-exceptions); only resource exhaustion throws.
#if defined(__cpp_exceptions)
#define SW_TRY try
#define SW_CATCH_ALL catch (...)
#else
#define SW_TRY if (true)
#define SW_CATCH_ALL else
#endif

namespace sw::gen {

using json::Value;

struct Error {
  std::string param;
  std::string code;
};

struct Errors {
  std::vector<Error> list;
  void add(std::string_view param, std::string_view code) {
    list.push_back(Error{std::string(param), std::string(code)});
  }
  bool empty() const { return list.empty(); }
  bool validate_only = false;
  // Runners call this after validation: true means "do not generate".
  bool stop() const { return validate_only || !list.empty(); }
};

// Generator output (everything but the envelope fields).
struct Output {
  Status status = Status::ok;
  Value params = Value::object();
  Value grid;  // object, or null for contradiction
  Value nodes = Value::array();
  Value edges = Value::array();
  Value placements = Value::array();
  Value markers = Value::array();
  Value stats = Value::object();
};

// Validates the declared parameters of one generator.
class Params {
 public:
  Params(const Value& p, Errors& e) : p_(p), e_(e) {}

  // Integer parameter in [lo, hi]. Returns def when absent; sets ok=false on error.
  std::int64_t integer(std::string_view key, std::int64_t def, std::int64_t lo, std::int64_t hi);
  // String enum parameter.
  std::string enumeration(std::string_view key, std::string_view def,
                          std::initializer_list<std::string_view> options);
  // Raw access for custom parameters (declares the key). nullptr when absent.
  const Value* raw(std::string_view key);
  void error(std::string_view key, std::string_view code) { e_.add(key, code); bad(key); }
  bool ok(std::string_view key) const;  // declared key present-and-valid or absent
  void finish();                        // reports unknown keys

 private:
  void declare(std::string_view key) { declared_.emplace_back(key); }
  void bad(std::string_view key) { bad_.emplace_back(key); }
  const Value& p_;
  Errors& e_;
  std::vector<std::string> declared_;
  std::vector<std::string> bad_;
};

using RunFn = void (*)(const Value& params, Pcg32& rng, Errors& errors, Output& out);

void run_maze(std::string_view id, const Value& params, Pcg32& rng, Errors& errors, Output& out);
void run_cave(const Value& params, Pcg32& rng, Errors& errors, Output& out);
void run_terrain(const Value& params, Pcg32& rng, Errors& errors, Output& out);
void run_td_route(const Value& params, Pcg32& rng, Errors& errors, Output& out);
void run_bsp(const Value& params, Pcg32& rng, Errors& errors, Output& out);
void run_dungeon_graph(const Value& params, Pcg32& rng, Errors& errors, Output& out);
void run_wfc(const Value& params, Pcg32& rng, Errors& errors, Output& out);
void run_building(const Value& params, Pcg32& rng, Errors& errors, Output& out);

// ---- result helpers ----
inline Value I(std::int64_t v) { return Value::integer(v); }
inline Value S(std::string v) { return Value::string(std::move(v)); }

Value make_layer_u8(std::span<const std::uint8_t> cells);
Value make_layer_u16(std::span<const std::uint16_t> cells);
Value make_grid(int w, int h, Value legend, Value layers);
Value legend(std::initializer_list<std::pair<std::string_view, std::string_view>> entries);
void add_marker(Output& out, std::string_view kind, std::int64_t x, std::int64_t y);
Value node(std::int64_t id, std::int64_t x, std::int64_t y, std::int64_t w, std::int64_t h,
           std::int64_t floor, std::vector<std::string> tags);

}  // namespace sw::gen
