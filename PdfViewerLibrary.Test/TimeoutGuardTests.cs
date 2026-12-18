using System.Threading;
using Xunit;

namespace PdfViewerLibrary.Test
{
    public class TimeoutGuardTests
    {
        [Fact]
        public void TimeOut_RunsTheActionOnce_AndCompleteReportsIt()
        {
            var guard = new TimeoutGuard();
            using (var fired = new ManualResetEvent(false))
            {
                var calls = 0;
                guard.Start(20, () =>
                {
                    Interlocked.Increment(ref calls);
                    fired.Set();
                });

                Assert.True(fired.WaitOne(5000));
                Assert.True(guard.TimedOut);
                Assert.False(guard.Complete());
                Thread.Sleep(100);
                Assert.Equal(1, calls);
            }
        }

        [Fact]
        public void Complete_BeforeTheTimeOut_PreventsTheAction()
        {
            var guard = new TimeoutGuard();
            var calls = 0;
            guard.Start(50, () => Interlocked.Increment(ref calls));

            Assert.True(guard.Complete());
            Thread.Sleep(300);

            Assert.Equal(0, calls);
            Assert.False(guard.TimedOut);
        }

        [Fact]
        public void Complete_WithoutStart_Succeeds()
        {
            Assert.True(new TimeoutGuard().Complete());
        }

        [Fact]
        public void CompleteRacingTheTimeOut_NeverRunsTheActionAfterCompleteWon()
        {
            int completeWon = 0, timeOutWon = 0;
            for (var i = 0; i < 200; i++)
            {
                var guard = new TimeoutGuard();
                var calls = 0;
                using (var fired = new ManualResetEvent(false))
                {
                    guard.Start(1, () =>
                    {
                        Interlocked.Increment(ref calls);
                        fired.Set();
                    });
                    Thread.Sleep(i % 25);
                    var won = guard.Complete();
                    if (won)
                    {
                        completeWon++;
                        Thread.Sleep(5);
                        Assert.Equal(0, calls);
                    }
                    else
                    {
                        timeOutWon++;
                        Assert.True(fired.WaitOne(5000));
                        Assert.Equal(1, calls);
                    }
                    Assert.Equal(!won, guard.TimedOut);
                }
            }

            // Both outcomes must have been exercised, or the race was not tested.
            Assert.True(completeWon > 0);
            Assert.True(timeOutWon > 0);
        }
    }
}
