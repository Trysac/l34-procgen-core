// Layer encodings (spec 3.2), Base64 and SHA-256.
#pragma once

#include <array>
#include <cstdint>
#include <span>
#include <string>
#include <string_view>
#include <vector>

namespace sw {

std::string base64_encode(std::span<const std::uint8_t> bytes);
bool base64_decode(std::string_view text, std::vector<std::uint8_t>& out);

std::string rle_u8_base64(std::span<const std::uint8_t> cells);
std::string rle_u16_base64(std::span<const std::uint16_t> cells);
// Decodes either encoding back into values; false on malformed data.
bool rle_decode(std::string_view encoding, std::string_view data, std::vector<std::uint32_t>& out);

std::array<std::uint8_t, 32> sha256(std::string_view bytes);

}  // namespace sw
