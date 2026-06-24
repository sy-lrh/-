using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Communication.Core.Utils
{
    public static class ThreadUtils
    {
        public delegate bool QuitCondition();
        public static bool WaitUntil(QuitCondition condition, int timeout_ms)
        {
            DateTime? dtTimeout = null;

            if (timeout_ms > 0)
            {
                dtTimeout = DateTime.UtcNow.AddMilliseconds(timeout_ms);
            }

            while (!condition.Invoke())
            {
                if (dtTimeout != null && dtTimeout < DateTime.UtcNow) 
                    return false; // timeout!
                Thread.Sleep(100);
            }

            return true;
        }

        public static bool WaitUntil(QuitCondition condition, TimeSpan timeout_ms,int intervale_ms=100)
        {
            DateTime? dtTimeout = null;

            if (timeout_ms.TotalMilliseconds > 0)
            {
                dtTimeout = DateTime.UtcNow.Add(timeout_ms);
            }

            while (!condition.Invoke())
            {
                if (dtTimeout != null && dtTimeout < DateTime.UtcNow)
                    return false; // timeout!
                Thread.Sleep(intervale_ms);
            }
            return true;
        }

    }
}

