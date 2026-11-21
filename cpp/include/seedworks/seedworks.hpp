// Seedworks: deterministic procedural generation (C++20 implementation of spec 1.0.0).
#pragma once

#include <array>
#include <cstdint>
#include <string>
#include <string_view>

namespace sw {

inline constexpr std::string_view kLibraryVersion = "1.0.0";
inline constexpr std::string_view kSpecVersion = "1.0.0";
inline constexpr std::string_view kRequestSchema = "procgen-request.v1";
inline constexpr std::string_view kResultSchema = "procgen-result.v1";
inline constexpr std::size_t kMaxRequestBytes = 65536;

inline constexpr std::array<std::string_view, 13> kGeneratorIds = {
    "maze.backtracker", "maze.prim",     "maze.kruskal",       "maze.wilson",  "maze.eller",
    "maze.growing_tree", "cave.cellular", "terrain.fbm",       "path.td_route", "dungeon.bsp",
    "dungeon.graph",    "wfc.tiled",     "building.floorplan"};

enum class Status { ok, contradiction, invalid_params };

struct Result {
  Status status = Status::invalid_params;
  std::string json;  // canonical (RFC 8785) procgen-result.v1 document
};

// Never throws for bad input; malformed requests yield Status::invalid_params.
Result generate(std::string_view request_json);

// Lower-case hex SHA-256 of the canonical form of `json`. Returns an empty string when the
// input is not valid strict JSON or contains a non-integer number.
std::string hash_canonical(std::string_view json);

// Canonical re-serialisation of `json` (same acceptance rules as hash_canonical); false on error.
bool canonicalize(std::string_view json, std::string& out);

// Lower-case hex SHA-256 of raw bytes.
std::string sha256_hex(std::string_view bytes);

std::string_view status_name(Status s);

}  // namespace sw
