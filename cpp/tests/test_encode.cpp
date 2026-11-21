#include <catch2/catch_test_macros.hpp>
#include <string>
#include <vector>

#include "encode.hpp"
#include "seedworks/seedworks.hpp"
#include "test_helpers.hpp"
#include "tilesets.hpp"

TEST_CASE("base64 RFC 4648 vectors", "[encode]") {
  auto b = [](std::string s) { return sw::base64_encode(std::vector<std::uint8_t>(s.begin(), s.end())); };
  CHECK(b("") == "");
  CHECK(b("f") == "Zg==");
  CHECK(b("fo") == "Zm8=");
  CHECK(b("foo") == "Zm9v");
  CHECK(b("foob") == "Zm9vYg==");
  CHECK(b("fooba") == "Zm9vYmE=");
  CHECK(b("foobar") == "Zm9vYmFy");
  std::vector<std::uint8_t> out;
  CHECK(sw::base64_decode("Zm9vYmE=", out));
  CHECK(std::string(out.begin(), out.end()) == "fooba");
  CHECK_FALSE(sw::base64_decode("Zm9", out));
  CHECK_FALSE(sw::base64_decode("Z=9v", out));
}

TEST_CASE("u8 RLE splits runs into chunks of at most 255", "[encode]") {
  std::vector<std::uint8_t> cells(600, 7);
  cells.push_back(1);
  cells.push_back(1);
  std::vector<std::uint8_t> expect = {255, 7, 255, 7, 90, 7, 2, 1};
  CHECK(sw::rle_u8_base64(cells) == sw::base64_encode(expect));
  std::vector<std::uint32_t> back;
  REQUIRE(sw::rle_decode("u8-rle-base64", sw::rle_u8_base64(cells), back));
  CHECK(back.size() == cells.size());
  CHECK(sw::rle_u8_base64(std::vector<std::uint8_t>{}).empty());
}

TEST_CASE("u16le RLE", "[encode]") {
  std::vector<std::uint16_t> cells = {0x1234, 0x1234, 0xFFFF, 0};
  std::vector<std::uint8_t> expect = {2, 0x34, 0x12, 1, 0xFF, 0xFF, 1, 0, 0};
  CHECK(sw::rle_u16_base64(cells) == sw::base64_encode(expect));
  std::vector<std::uint32_t> back;
  REQUIRE(sw::rle_decode("u16le-rle-base64", sw::rle_u16_base64(cells), back));
  CHECK(back == std::vector<std::uint32_t>{0x1234, 0x1234, 0xFFFF, 0});
}

TEST_CASE("SHA-256 FIPS 180-2 vectors", "[encode]") {
  CHECK(sw::sha256_hex("") == "e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855");
  CHECK(sw::sha256_hex("abc") == "ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad");
  CHECK(sw::sha256_hex("abcdbcdecdefdefgefghfghighijhijkijkljklmklmnlmnomnopnopq") ==
        "248d6a61d20638b8e5c026930c3e6039a33ce45964ff2167f6ecedd419db06c1");
  CHECK(sw::sha256_hex(std::string(1000000, 'a')) ==
        "cdc76e5c9914fb9281a1c7e284d73e67f1809a48a497200e046d39ccc7112cd0");
}

TEST_CASE("embedded tilesets are byte-identical to spec/tilesets/*.json", "[encode][tilesets]") {
  auto sets = sw::embedded_tilesets();
  REQUIRE(sets.size() == 3);
  for (auto [name, text] : sets) {
    std::string file = swt::read_file(std::string(SEEDWORKS_SPEC_DIR) + "/tilesets/" + std::string(name) + ".json");
    std::string lf;
    for (char c : file)
      if (c != '\r') lf.push_back(c);
    INFO(name);
    REQUIRE(!lf.empty());
    CHECK(lf == text);
    const sw::Tileset* ts = sw::builtin_tileset(name);
    REQUIRE(ts != nullptr);
    CHECK(!ts->tiles.empty());
  }
}
