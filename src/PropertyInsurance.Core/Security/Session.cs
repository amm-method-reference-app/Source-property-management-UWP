using System;
using PropertyInsurance.Core.Domain;

namespace PropertyInsurance.Core.Security
{
    /// <summary>In-process session. Held by the desktop client; every service call re-checks it.</summary>
    public sealed class Session
    {
        public Session(string userName, string role, DateTime nowUtc)
        {
            UserName = userName;
            Role = role;
            LoginUtc = nowUtc;
            LastActivityUtc = nowUtc;
        }

        public string UserName { get; private set; }
        public string Role { get; private set; }
        public DateTime LoginUtc { get; private set; }
        public DateTime LastActivityUtc { get; private set; }

        public bool IsExpired(DateTime nowUtc, int timeoutMinutes)
        {
            return nowUtc - LastActivityUtc > TimeSpan.FromMinutes(timeoutMinutes);
        }

        public void Touch(DateTime nowUtc)
        {
            LastActivityUtc = nowUtc;
        }
    }
}
