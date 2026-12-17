using System;
using PropertyInsurance.Core.Config;
using PropertyInsurance.Core.Data;
using PropertyInsurance.Core.Domain;
using PropertyInsurance.Core.Security;

namespace PropertyInsurance.Core.Services
{
    /// <summary>Login, logout, lockout and password change. Generic messages avoid revealing which user exists.</summary>
    public sealed class AuthService : ServiceBase
    {
        private readonly UserRepository _users = new UserRepository();
        private readonly AppSettings _settings;

        public AuthService(Database db, IClock clock, AppSettings settings) : base(db, clock)
        {
            if (settings == null) throw new ArgumentNullException("settings");
            _settings = settings;
        }

        public Session Login(string userName, string password)
        {
            if (string.IsNullOrWhiteSpace(userName) || string.IsNullOrEmpty(password))
            {
                throw new UnauthorizedAccessException("User name and password are required.");
            }

            string outcome;
            Session session = null;
            using (var uow = new UnitOfWork(Db, writable: true))
            {
                UserCredential cred = _users.FindCredential(uow, userName.Trim());
                DateTime now = Clock.UtcNow;

                if (cred == null)
                {
                    outcome = "DENIED";
                    Audit.Insert(uow, now, userName.Trim(), "LOGIN", "app_user", null, "DENIED", "unknown user");
                }
                else if (cred.User.LockedUntilUtc.HasValue && cred.User.LockedUntilUtc.Value > now)
                {
                    outcome = "DENIED";
                    Audit.Insert(uow, now, cred.User.UserName, "LOGIN", "app_user", cred.User.Id.ToString(), "DENIED", "account locked");
                }
                else if (!cred.User.IsActive)
                {
                    outcome = "DENIED";
                    Audit.Insert(uow, now, cred.User.UserName, "LOGIN", "app_user", cred.User.Id.ToString(), "DENIED", "account inactive");
                }
                else if (!PasswordHasher.Verify(password, cred.PasswordHash))
                {
                    int attempts = cred.User.FailedAttempts + 1;
                    DateTime? until = attempts >= _settings.LockoutThreshold ? now.AddMinutes(_settings.LockoutMinutes) : (DateTime?)null;
                    _users.RecordFailure(uow, cred.User.Id, attempts, until);
                    outcome = "DENIED";
                    Audit.Insert(uow, now, cred.User.UserName, "LOGIN", "app_user", cred.User.Id.ToString(), "DENIED", "bad password");
                }
                else
                {
                    _users.RecordSuccess(uow, cred.User.Id);
                    session = new Session(cred.User.UserName, cred.User.Role, now);
                    outcome = "SUCCESS";
                    Audit.Insert(uow, now, cred.User.UserName, "LOGIN", "app_user", cred.User.Id.ToString(), "SUCCESS", null);
                }
                uow.Commit();
            }

            if (session == null)
            {
                throw new UnauthorizedAccessException("Sign-in failed. Check the user name and password.");
            }
            return session;
        }

        /// <summary>Returns false when the session has expired. The caller must then ask the user to sign in again.</summary>
        public bool IsSessionValid(Session session)
        {
            if (session == null) return false;
            if (session.IsExpired(Clock.UtcNow, _settings.SessionTimeoutMinutes)) return false;
            session.Touch(Clock.UtcNow);
            return true;
        }

        public void Logout(Session session)
        {
            if (session == null) return;
            using (var uow = new UnitOfWork(Db, writable: true))
            {
                Audit.Insert(uow, Clock.UtcNow, session.UserName, "LOGOUT", "app_user", null, "SUCCESS", null);
                uow.Commit();
            }
        }

        public void ChangePassword(Session session, string currentPassword, string newPassword)
        {
            if (session == null) throw new UnauthorizedAccessException("Sign in is required.");
            if (newPassword == null || newPassword.Length < 10)
            {
                throw new ArgumentException("New password must be at least 10 characters.");
            }

            using (var uow = new UnitOfWork(Db, writable: true))
            {
                UserCredential cred = _users.FindCredential(uow, session.UserName);
                if (cred == null || !PasswordHasher.Verify(currentPassword, cred.PasswordHash))
                {
                    Audit.Insert(uow, Clock.UtcNow, session.UserName, "PASSWORD_CHANGE", "app_user", null, "DENIED", "current password mismatch");
                    uow.Commit();
                    throw new UnauthorizedAccessException("Current password is incorrect.");
                }
                _users.SetPassword(uow, cred.User.Id, PasswordHasher.Hash(newPassword), Clock.UtcNow);
                Audit.Insert(uow, Clock.UtcNow, session.UserName, "PASSWORD_CHANGE", "app_user", cred.User.Id.ToString(), "SUCCESS", null);
                uow.Commit();
            }
        }

        public System.Collections.Generic.List<AppUser> ListUsers(Session session)
        {
            Authorization.Require(session, Permission.AdminManage);
            return Read(uow => _users.List(uow));
        }

        public void CreateUser(Session session, string userName, string fullName, string role, string initialPassword)
        {
            if (string.IsNullOrWhiteSpace(userName) || userName.Trim().Length > 40) throw new ArgumentException("User name is required (max 40 characters).");
            if (string.IsNullOrWhiteSpace(fullName)) throw new ArgumentException("Full name is required.");
            if (initialPassword == null || initialPassword.Length < 10) throw new ArgumentException("Initial password must be at least 10 characters.");
            if (!IsKnownRole(role)) throw new ArgumentException("Unknown role.");

            Write(session, Permission.AdminManage, "CREATE_USER", "app_user", uow =>
            {
                _users.Insert(uow, userName.Trim(), fullName.Trim(), role, PasswordHasher.Hash(initialPassword), Clock.UtcNow);
                return Tuple.Create(true, userName.Trim());
            });
        }

        public static bool IsKnownRole(string role)
        {
            return role == Authorization.Admin || role == Authorization.Underwriter || role == Authorization.Agent
                || role == Authorization.Claims || role == Authorization.Billing;
        }
    }
}
