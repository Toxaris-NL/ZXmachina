namespace ZXmachina.Core.Video;

/// <summary>Visible border preset sizes.</summary>
public enum BorderPreset
{
    None,
    Small,
    Normal,
    Full,
}

/// <summary>
/// Progressive scanline/T-state renderer for the 48K ULA display into a reusable <c>uint[]</c> framebuffer.
/// </summary>
public sealed class Renderer
{
    private readonly int _borderLeft;
    private readonly int _borderRight;
    private readonly int _borderTop;
    private readonly int _borderBottom;
    private readonly Palette _palette;
    private readonly uint[] _framebuffer;
    private int _renderedTState;

    public Renderer(BorderPreset border = BorderPreset.Normal, Palette? palette = null)
    {
        (_borderLeft, _borderRight, _borderTop, _borderBottom) = border switch
        {
            BorderPreset.None => (0, 0, 0, 0),
            BorderPreset.Small => (16, 16, 16, 16),
            BorderPreset.Full => (48, 48, 64, 56),
            _ => (48, 48, 48, 56),
        };

        Width = _borderLeft + 256 + _borderRight;
        Height = _borderTop + 192 + _borderBottom;
        _palette = palette ?? new Palette();
        _framebuffer = new uint[Width * Height];
    }

    /// <summary>Framebuffer width in pixels (default 352).</summary>
    public int Width { get; }

    /// <summary>Framebuffer height in pixels (default 296).</summary>
    public int Height { get; }

    /// <summary>Reusable <c>0xAARRGGBB</c> framebuffer.</summary>
    public ReadOnlySpan<uint> Framebuffer => _framebuffer;

    /// <summary>Resets the beam cursor at the start of a new frame.</summary>
    public void BeginFrame() => _renderedTState = 0;

    /// <summary>Renders pixels from the current beam position up to <paramref name="targetTState"/>.</summary>
    public void RenderUpTo(int targetTState, ReadOnlySpan<byte> screenPage, byte borderColor, bool flashInverted)
    {
        int end = targetTState < Timing.TStatesPerFrame48K ? targetTState : Timing.TStatesPerFrame48K;
        if (end <= _renderedTState)
        {
            return;
        }

        int visTop = 64 - _borderTop;
        int visBottom = 256 + _borderBottom;
        int visLeftT = 24 - (_borderLeft >> 1);
        int visRightT = 152 + (_borderRight >> 1);
        uint borderBgra = _palette[borderColor & 0x07];

        for (int t = _renderedTState; t < end; t++)
        {
            int line = t / Timing.TStatesPerLine;
            if (line < visTop || line >= visBottom)
            {
                continue;
            }

            int colT = t - (line * Timing.TStatesPerLine);
            if (colT < visLeftT || colT >= visRightT)
            {
                continue;
            }

            int fbOffset = ((line - visTop) * Width) + ((colT - visLeftT) << 1);

            if (line >= 64 && line < 256 && colT >= 24 && colT < 152)
            {
                int y = line - 64;
                int px = (colT - 24) << 1;
                int charCol = px >> 3;
                int bit = 7 - (px & 7);

                int bitmapAddr = ((y & 0xC0) << 5) | ((y & 0x07) << 8) | ((y & 0x38) << 2) | charCol;
                int attrAddr = 0x1800 + ((y >> 3) << 5) + charCol;

                byte pixels = screenPage[bitmapAddr];
                byte attr = screenPage[attrAddr];
                bool swap = flashInverted && (attr & 0x80) != 0;
                int bright = (attr & 0x40) != 0 ? 8 : 0;

                uint ink = _palette[bright | (attr & 0x07)];
                uint paper = _palette[bright | ((attr >> 3) & 0x07)];
                if (swap)
                {
                    (ink, paper) = (paper, ink);
                }

                _framebuffer[fbOffset] = ((pixels >> bit) & 1) != 0 ? ink : paper;
                _framebuffer[fbOffset + 1] = ((pixels >> (bit - 1)) & 1) != 0 ? ink : paper;
            }
            else
            {
                _framebuffer[fbOffset] = borderBgra;
                _framebuffer[fbOffset + 1] = borderBgra;
            }
        }

        _renderedTState = end;
    }
}
