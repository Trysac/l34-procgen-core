// C ABI for FFI and WASM hosts. Returned strings are NUL-terminated and owned by the caller
// (release them with sw_free).
#include <cstdlib>
#include <cstring>

#include "seedworks/capi.h"
#include "gen_common.hpp"
#include "seedworks/seedworks.hpp"

namespace {
const char* dup(const std::string& s) {
  char* p = static_cast<char*>(std::malloc(s.size() + 1));
  if (p == nullptr) return nullptr;
  std::memcpy(p, s.data(), s.size());
  p[s.size()] = '\0';
  return p;
}
}  // namespace

extern "C" {

const char* sw_generate(const char* req, size_t len) {
  SW_TRY {
    return dup(sw::generate(std::string_view(req == nullptr ? "" : req, req == nullptr ? 0 : len)).json);
  } SW_CATCH_ALL {
    return nullptr;
  }
}

const char* sw_hash(const char* json, size_t len) {
  if (len > (std::size_t{16} << 20)) return dup(std::string());  // hash input capped at 16 MB
  SW_TRY {
    return dup(sw::hash_canonical(std::string_view(json == nullptr ? "" : json, json == nullptr ? 0 : len)));
  } SW_CATCH_ALL {
    return nullptr;
  }
}

void sw_free(const char* p) { std::free(const_cast<char*>(p)); }

void* sw_alloc(size_t n) { return std::malloc(n == 0 ? 1 : n); }

void sw_dealloc(void* p, size_t n) {
  (void)n;
  std::free(p);
}

}  // extern "C"
