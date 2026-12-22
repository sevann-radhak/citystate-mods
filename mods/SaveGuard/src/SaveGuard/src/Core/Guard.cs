using System;

namespace SaveGuard.Core
{
    public static class Guard
    {
        public static bool Run(Action step, Action<string> log)
        {
            try
            {
                step();
                return true;
            }
            catch (Exception ex)
            {
                try { log(ex.ToString()); } catch (Exception) { }
                return false;
            }
        }
    }
}
