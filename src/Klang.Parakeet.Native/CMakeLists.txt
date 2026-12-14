cmake_minimum_required(VERSION 3.26)
project(KlangParakeetNative LANGUAGES C CXX)

set(NEMO_SPEECH_GGML_PATCHED OFF CACHE BOOL "" FORCE)
set(NEMO_SPEECH_BUILD_ASR ON CACHE BOOL "" FORCE)
set(NEMO_SPEECH_BUILD_DIAR OFF CACHE BOOL "" FORCE)
set(NEMO_SPEECH_BUILD_TTS OFF CACHE BOOL "" FORCE)
set(NEMO_SPEECH_BUILD_NMT OFF CACHE BOOL "" FORCE)
set(NEMO_SPEECH_BUILD_CLI OFF CACHE BOOL "" FORCE)
set(NEMO_SPEECH_BUILD_MIC_CAPTURE OFF CACHE BOOL "" FORCE)
set(NEMO_SPEECH_BUILD_HTTP OFF CACHE BOOL "" FORCE)
set(NEMO_SPEECH_BUILD_GRPC OFF CACHE BOOL "" FORCE)
set(NEMO_SPEECH_BUILD_TESTS OFF CACHE BOOL "" FORCE)
set(NEMO_SPEECH_BUILD_EXAMPLES OFF CACHE BOOL "" FORCE)

# NeMo-Speech resolves SentencePiece with find_library(). With the Visual Studio
# multi-config generator that lookup can select vcpkg's debug/lib archive even
# for a Release build, which then fails at link time with MDd/MD mismatches.
# Pin the release archive explicitly so every configuration uses the same CRT.
if(WIN32 AND DEFINED VCPKG_INSTALLED_DIR AND DEFINED VCPKG_TARGET_TRIPLET)
    set(_sentencepiece_root "${VCPKG_INSTALLED_DIR}/${VCPKG_TARGET_TRIPLET}")
    set(SENTENCEPIECE_LIB "${_sentencepiece_root}/lib/sentencepiece.lib" CACHE FILEPATH "Release SentencePiece static library" FORCE)
    set(SENTENCEPIECE_INCLUDE_DIR "${_sentencepiece_root}/include" CACHE PATH "SentencePiece headers" FORCE)
    if(NOT EXISTS "${SENTENCEPIECE_LIB}")
        message(FATAL_ERROR "SentencePiece release library not found at ${SENTENCEPIECE_LIB}")
    endif()
endif()

add_subdirectory(${CMAKE_CURRENT_LIST_DIR}/../../third_party/NeMo-Speech.cpp ${CMAKE_CURRENT_BINARY_DIR}/nemo-speech)

# Keep the pinned submodule clean. Generate one reviewed source override replacing
# the upstream fixed four-thread compute call with a process-local atomic setting.
set(_runtime_dir "${CMAKE_CURRENT_LIST_DIR}/../../third_party/NeMo-Speech.cpp/src/runtime/ggml")
get_filename_component(_runtime_dir "${_runtime_dir}" ABSOLUTE)
file(READ "${_runtime_dir}/session.cpp" _session_source)
set(_fixed_call "ggml_graph_compute_helper_async(sched.get(), cr.gf, 4)")
string(FIND "${_session_source}" "${_fixed_call}" _call_position)
if(_call_position LESS 0)
    message(FATAL_ERROR "Pinned NeMo compute call changed; review thread-control override.")
endif()
string(REPLACE "${_fixed_call}" "ggml_graph_compute_helper_async(sched.get(), cr.gf, klang_parakeet_get_threads())" _session_source "${_session_source}")
file(WRITE "${CMAKE_CURRENT_BINARY_DIR}/klang-session.cpp" "extern \"C\" int klang_parakeet_get_threads();\n${_session_source}")
get_target_property(_runtime_sources nemo_speech_runtime_ggml SOURCES)
list(REMOVE_ITEM _runtime_sources "${_runtime_dir}/session.cpp")
list(APPEND _runtime_sources "${CMAKE_CURRENT_BINARY_DIR}/klang-session.cpp")
set_property(TARGET nemo_speech_runtime_ggml PROPERTY SOURCES "${_runtime_sources}")
target_sources(nemo_speech_asr PRIVATE "${CMAKE_CURRENT_LIST_DIR}/thread_control.cpp")

# NeMo's C ABI target points its build interface at ${CMAKE_SOURCE_DIR}/include,
# which is correct when NeMo is the top-level project. In this wrapper the public
# headers live in the submodule, so add that directory explicitly.
target_include_directories(nemo_speech_asr_c PUBLIC
    "${CMAKE_CURRENT_LIST_DIR}/../../third_party/NeMo-Speech.cpp/include")

# The vcpkg SentencePiece package references Abseil's flag implementation.
# vcpkg ships that component as separate static libraries and its exported
# target list does not include them, so NeMo's ASR DLL would otherwise fail
# with unresolved absl::flags_internal symbols. Link the archives directly.
if(WIN32)
    file(GLOB ABSL_FLAG_LIBS
        "${VCPKG_INSTALLED_DIR}/${VCPKG_TARGET_TRIPLET}/lib/absl_flags_*.lib")
    if(ABSL_FLAG_LIBS)
        target_link_libraries(nemo_speech_asr PRIVATE ${ABSL_FLAG_LIBS})
    else()
        message(WARNING "No Abseil flag libraries found below ${VCPKG_INSTALLED_DIR}/${VCPKG_TARGET_TRIPLET}/lib")
    endif()
endif()
