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
            for (var i = 0; i < 200; i++)
            {
                var guard = new TimeoutGuard();
                var calls = 0;
                guard.Start(1, () => Interlocked.Increment(ref calls));
                Thread.Sleep(i % 3);
                var won = guard.Complete();
                Thread.Sleep(20);

                Assert.Equal(won ? 0 : 1, calls);
                Assert.Equal(!won, guard.TimedOut);
            }
        }
    }
}
