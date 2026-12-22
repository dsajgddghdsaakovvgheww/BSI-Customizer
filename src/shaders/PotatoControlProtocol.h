#pragma once
#include <cstdint>

namespace BsiShaders {
// Local named-pipe packet. Fixed-width fields keep the UI and injected module
// independent of Qt/C++ ABI details; every field is validated by the receiver.
struct PotatoControlPacket {
    std::uint32_t magic=0x42535054u; // "BSPT"
    std::uint16_t version=1;
    std::uint16_t bytes=20;
    std::uint32_t enabled=0;
    std::uint32_t reviewed=0;
    std::int32_t strength=100;
};
static_assert(sizeof(PotatoControlPacket)==20,"Potato pipe packet layout changed");
constexpr std::uint32_t potatoControlMagic=0x42535054u;
constexpr std::uint16_t potatoControlVersion=1;
} // namespace BsiShaders
