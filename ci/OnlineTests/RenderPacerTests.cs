using System;
using Bubba.Online;
using Xunit;

public class RenderPacerTests
{
    /// A device: a drawn frame takes `drawnMs`, an undrawn one `bareMs`. Runs the pacer on it for a while
    /// and says how the last stretch went: seconds per frame on average, and the share of frames drawn.
    private static (double perFrame, double drawnShare) Run(RenderPacer p, double drawnMs, double bareMs, double tick, int frames = 1500, int measured = 360)
    {
        double last = 0, sum = 0;
        int drawn = 0;
        for (int i = 0; i < frames; i++)
        {
            bool draw = p.DrawNext(last, tick);
            last = (draw ? drawnMs : bareMs) / 1000.0;
            if (i >= frames - measured) { sum += last; if (draw) drawn++; }
        }
        return (sum / measured, drawn / (double)measured);
    }

    private const double Tick30 = 1 / 30.0, Tick60 = 1 / 60.0;

    [Theory]
    [InlineData(16.7, 16.7, 30)]
    [InlineData(30, 16.7, 30)]
    [InlineData(16.7, 16.7, 60)]
    public void A_device_that_draws_fast_enough_draws_every_frame(double drawnMs, double bareMs, int ticksPerSecond)
    {
        var r = Run(new RenderPacer(), drawnMs, bareMs, 1.0 / ticksPerSecond);
        Assert.Equal(1.0, r.drawnShare);
    }

    [Fact]
    public void Knows_nothing_yet_so_draws()
    {
        Assert.True(new RenderPacer().DrawNext(0, Tick30));
    }

    [Fact]
    public void A_slow_phone_skips_enough_drawing_to_keep_the_fight_at_full_speed()
    {
        // 50 ms drawn, 16.7 ms undrawn, 33.3 ms ticks: every other frame drawn averages 33.3 ms.
        var r = Run(new RenderPacer(), 50, 16.7, Tick30);
        Assert.True(r.perFrame <= Tick30 * 1.06, $"{r.perFrame * 1000:0.0} ms a frame");
        Assert.InRange(r.drawnShare, 0.45, 0.6);
        // 62 ms drawn needs two undrawn after each: (62 + 2 * 16.7) / 3 = 31.8 ms.
        r = Run(new RenderPacer(), 62, 16.7, Tick30);
        Assert.True(r.perFrame <= Tick30 * 1.06, $"{r.perFrame * 1000:0.0} ms a frame");
        Assert.InRange(r.drawnShare, 0.3, 0.45);
        // Measured on a phone-speed browser: 94 ms drawn, 17 ms undrawn. Four undrawn after each: 32.4 ms.
        r = Run(new RenderPacer(), 94, 17, Tick30, 3000, 700);
        Assert.True(r.perFrame <= Tick30 * 1.06, $"{r.perFrame * 1000:0.0} ms a frame");
        Assert.InRange(r.drawnShare, 0.18, 0.25);
    }

    [Fact]
    public void Never_leaves_more_than_the_most_frames_in_a_row_undrawn()
    {
        var p = new RenderPacer();
        double last = 0;
        int undrawn = 0;
        for (int i = 0; i < 3000; i++)
        {
            bool draw = p.DrawNext(last, Tick30);
            last = draw ? 0.2 : 0.0167;
            undrawn = draw ? 0 : undrawn + 1;
            Assert.True(undrawn <= RenderPacer.MostSkips);
        }
    }

    [Fact]
    public void Skipping_that_gains_too_little_is_given_up()
    {
        // 24 ms drawn, 16.7 ms undrawn, 16.7 ms ticks: one skip only gains 15%, not worth a choppy picture.
        Assert.True(Run(new RenderPacer(), 24, 16.7, Tick60).drawnShare > 0.9);
        // Undrawn frames as slow as drawn ones (the work isn't in the drawing): skipping gains nothing.
        Assert.True(Run(new RenderPacer(), 60, 60, Tick30).drawnShare > 0.9);
    }

    [Fact]
    public void One_hiccup_does_not_start_skipping()
    {
        var p = new RenderPacer();
        Run(p, 16.7, 16.7, Tick30, 300, 10);
        Assert.True(p.DrawNext(0.5, Tick30));
        Assert.Equal(1.0, Run(p, 16.7, 16.7, Tick30, 300, 300).drawnShare);
    }

    [Fact]
    public void Draws_every_frame_again_when_the_device_speeds_up()
    {
        var p = new RenderPacer();
        Assert.True(Run(p, 62, 16.7, Tick30).drawnShare < 0.5);
        Assert.Equal(1.0, Run(p, 20, 16.7, Tick30).drawnShare);
    }
}
