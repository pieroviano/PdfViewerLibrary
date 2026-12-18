using System;
using System.Threading;

namespace PdfViewerLibrary
{
    /// <summary>
    /// Runs an action once after a time out unless <see cref="Complete" /> is called first. Once <see cref="Complete" />
    /// has returned the action neither runs nor is running, so it cannot act on a finished operation.
    /// </summary>
    internal sealed class TimeoutGuard
    {
        private const int Running = 0;
        private const int Completed = 1;
        private const int TimedOutState = 2;

        private int _state;
        private Timer _timer;

        /// <summary>
        /// Gets a value indicating whether the time out won the race against <see cref="Complete" />.
        /// </summary>
        public bool TimedOut
        {
            get { return Thread.VolatileRead(ref _state) == TimedOutState; }
        }

        /// <summary>
        /// Starts the time out.
        /// </summary>
        /// <param name="timeOutMilliseconds">The time out in milliseconds.</param>
        /// <param name="onTimeOut">The action to run, on a thread pool thread, when the time out elapses first.</param>
        public void Start(int timeOutMilliseconds, Action onTimeOut)
        {
            _timer = new Timer(
                _ =>
                {
                    if (Interlocked.CompareExchange(ref _state, TimedOutState, Running) == Running)
                    {
                        onTimeOut();
                    }
                },
                null,
                timeOutMilliseconds,
                Timeout.Infinite);
        }

        /// <summary>
        /// Ends the guard. After it returns with <c>true</c> the action never runs: the callback checks the state with an
        /// atomic exchange, so a callback that is still in flight does nothing. Waiting for a callback that did claim the
        /// time out is deliberately avoided, because the action may abort the calling thread and would wait for it.
        /// </summary>
        /// <returns><c>true</c> if the operation completed in time, <c>false</c> if the time out had already fired.</returns>
        public bool Complete()
        {
            var won = Interlocked.CompareExchange(ref _state, Completed, Running) == Running;
            var timer = Interlocked.Exchange(ref _timer, null);
            if (timer != null)
            {
                timer.Dispose();
            }

            return won;
        }
    }
}
