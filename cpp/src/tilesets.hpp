// Built-in WFC tilesets (embedded copies of spec/tilesets/*.json).
#pragma once

#include <cstdint>
#include <span>
#include <string>
#include <string_view>
#include <utility>
#include <vector>

#include "json.hpp"

namespace sw {

struct Tile {
  std::string name;
  std::uint32_t weight = 1;
  int sockets[4] = {0, 0, 0, 0};
};

struct Tileset {
  std::vector<Tile> tiles;
};

// (name, file contents) of every embedded tileset, byte-identical to spec/tilesets/<name>.json.
std::span<const std::pair<std::string_view, std::string_view>> embedded_tilesets();
const Tileset* builtin_tileset(std::string_view name);
// Validates {"tiles":[{"name","weight","sockets"}]} (spec 10); does not check for extra top-level keys.
bool parse_tileset(const json::Value& v, Tileset& out);

}  // namespace sw
