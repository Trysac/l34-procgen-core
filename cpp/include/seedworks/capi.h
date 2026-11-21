/* Seedworks C API (stable ABI for FFI and WebAssembly hosts). */
#ifndef SEEDWORKS_CAPI_H
#define SEEDWORKS_CAPI_H

#include <stddef.h>

#if defined(__wasm__)
#define SW_EXPORT(name) __attribute__((export_name(name)))
#else
#define SW_EXPORT(name)
#endif

#ifdef __cplusplus
extern "C" {
#endif

/* Canonical procgen-result.v1 JSON for a request (never NULL unless out of memory). */
SW_EXPORT("sw_generate") const char* sw_generate(const char* req, size_t len);
/* Lower-case hex SHA-256 of the canonical form of json; "" when json is invalid. */
SW_EXPORT("sw_hash") const char* sw_hash(const char* json, size_t len);
SW_EXPORT("sw_free") void sw_free(const char* p);
SW_EXPORT("sw_alloc") void* sw_alloc(size_t n);
SW_EXPORT("sw_dealloc") void sw_dealloc(void* p, size_t n);

#ifdef __cplusplus
}
#endif

#endif
