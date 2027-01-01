#pragma once

#include <cstdint>

// Kept free of Windows types.
namespace vcm
{
    // Weight of the overlay picture over the camera picture, moving towards the wanted one at constant speed.
    // It depends on elapsed time only, so a fade to the overlay ends on time even if the camera stops delivering.
    class Fade
    {
    public:
        static constexpr uint32_t DurationMs = 300;
        static constexpr uint32_t FullWeight = 256;

        // `gradual` false jumps to the wanted picture.
        void Update(uint64_t nowMs, bool wantOverlay, bool gradual)
        {
            uint64_t elapsed = m_started && nowMs > m_lastMs ? nowMs - m_lastMs : 0;
            m_started = true;
            m_lastMs = nowMs;

            uint32_t remaining = wantOverlay ? DurationMs - m_position : m_position;
            uint32_t step = !gradual || elapsed >= remaining ? remaining : static_cast<uint32_t>(elapsed);
            m_position = wantOverlay ? m_position + step : m_position - step;
        }

        bool AtOverlay() const { return m_position == DurationMs; }

        // 0 = camera only, FullWeight = overlay only.
        uint32_t Weight() const { return m_position * FullWeight / DurationMs; }

    private:
        uint32_t m_position = DurationMs; // the overlay is shown until the camera delivers
        uint64_t m_lastMs = 0;
        bool m_started = false;
    };

    inline void BlendRow(uint8_t* destination, const uint8_t* camera, const uint8_t* overlay, uint32_t count, uint32_t overlayWeight)
    {
        uint32_t cameraWeight = Fade::FullWeight - overlayWeight;
        for (uint32_t i = 0; i < count; i++)
        {
            destination[i] = static_cast<uint8_t>((camera[i] * cameraWeight + overlay[i] * overlayWeight + Fade::FullWeight / 2) / Fade::FullWeight);
        }
    }
}
