using ZXmachina.Core.Video;

namespace ZXmachina.Tests;

public class UlaTests
{
    [Fact]
    public void PaletteBlackStaysZeroWithBright()
    {
        var palette = new Palette(0xD7, 0xFF);
        Assert.Equal(0xFF000000u, palette[0]);
        Assert.Equal(0xFF000000u, palette[8]);
        Assert.Equal(0xFFD7D7D7u, palette[7]);
        Assert.Equal(0xFFFFFFFFu, palette[15]);
    }

    [Fact]
    public void FlashTogglesEvery16Frames()
    {
        var ula = new Ula();
        Assert.False(ula.FlashInverted);
        for (int i = 0; i < 16; i++)
        {
            ula.EndFrame();
        }

        Assert.True(ula.FlashInverted);
        for (int i = 0; i < 16; i++)
        {
            ula.EndFrame();
        }

        Assert.False(ula.FlashInverted);
    }

    [Fact]
    public void BorderStripeAppearsAtCorrespondingLineAndColumn()
    {
        var palette = new Palette();
        var renderer = new Renderer(BorderPreset.Normal, palette);
        var screen = new byte[16_384];

        renderer.BeginFrame();
        // Top border line 16 (first visible line), T-state 16*224 + 12 = 3596
        renderer.RenderUpTo(16 * 224 + 12, screen, borderColor: 1, flashInverted: false);
        renderer.RenderUpTo(69_888, screen, borderColor: 2, flashInverted: false);

        // First half of line 0 in framebuffer is blue (1), second half is red (2).
        Assert.Equal(palette[1], renderer.Framebuffer[0]);
        Assert.Equal(palette[2], renderer.Framebuffer[24]);
    }
}
