cmake_minimum_required(VERSION 3.24)
project(seedworks VERSION 1.0.0 LANGUAGES CXX)

option(SEEDWORKS_BUILD_TESTS "Build the Catch2 test suite" ${PROJECT_IS_TOP_LEVEL})

set(CMAKE_CXX_STANDARD 20)
set(CMAKE_CXX_STANDARD_REQUIRED ON)
set(CMAKE_CXX_EXTENSIONS OFF)
if(PROJECT_IS_TOP_LEVEL AND NOT CMAKE_BUILD_TYPE)
  set(CMAKE_BUILD_TYPE Release)
endif()

get_filename_component(SEEDWORKS_SPEC_DIR "${CMAKE_CURRENT_SOURCE_DIR}/../spec" ABSOLUTE)

add_library(seedworks STATIC
  src/json.cpp src/encode.cpp src/generate.cpp src/capi.cpp
  src/gen_maze.cpp src/gen_cave_terrain.cpp src/gen_td_route.cpp src/gen_dungeon.cpp
  src/gen_wfc.cpp src/gen_building.cpp)
target_include_directories(seedworks PUBLIC include PRIVATE src)
target_compile_features(seedworks PUBLIC cxx_std_20)
if(MSVC)
  target_compile_options(seedworks PRIVATE /W4 /permissive-)
else()
  target_compile_options(seedworks PRIVATE -Wall -Wextra -Wshadow -fno-strict-aliasing)
endif()

# The CLI help text is spec/cli-help.txt verbatim.
set(_help_inc "${CMAKE_CURRENT_BINARY_DIR}/generated/cli_help.inc")
file(READ "${SEEDWORKS_SPEC_DIR}/cli-help.txt" _help)
file(CONFIGURE OUTPUT "${_help_inc}" CONTENT "R\"SWHELP(${_help})SWHELP\"\n" @ONLY)
set_property(DIRECTORY APPEND PROPERTY CMAKE_CONFIGURE_DEPENDS "${SEEDWORKS_SPEC_DIR}/cli-help.txt")

add_executable(pgk cli/pgk.cpp)
target_include_directories(pgk PRIVATE src "${CMAKE_CURRENT_BINARY_DIR}/generated")
target_link_libraries(pgk PRIVATE seedworks)
if(WIN32 AND NOT MSVC)
  target_link_options(pgk PRIVATE -static)
endif()

if(SEEDWORKS_BUILD_TESTS)
  include(FetchContent)
  FetchContent_Declare(Catch2
    GIT_REPOSITORY https://github.com/catchorg/Catch2.git
    GIT_TAG v3.7.1
    GIT_SHALLOW TRUE)
  FetchContent_MakeAvailable(Catch2)
  enable_testing()
  add_executable(seedworks_tests
    tests/test_rng.cpp tests/test_json.cpp tests/test_encode.cpp tests/test_generators.cpp tests/test_golden.cpp tests/test_capi.cpp)
  target_include_directories(seedworks_tests PRIVATE src)
  target_link_libraries(seedworks_tests PRIVATE seedworks Catch2::Catch2WithMain)
  target_compile_definitions(seedworks_tests PRIVATE SEEDWORKS_SPEC_DIR="${SEEDWORKS_SPEC_DIR}")
  if(WIN32 AND NOT MSVC)
    target_link_options(seedworks_tests PRIVATE -static)
  endif()
  list(APPEND CMAKE_MODULE_PATH ${catch2_SOURCE_DIR}/extras)
  include(Catch)
  catch_discover_tests(seedworks_tests)
endif()
