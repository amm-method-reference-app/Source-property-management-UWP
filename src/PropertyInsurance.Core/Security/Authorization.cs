using System;
using System.Collections.Generic;

namespace PropertyInsurance.Core.Security
{
    public enum Permission
    {
        CustomerWrite,
        PolicyQuote,
        PolicyBind,
        PolicyReferralDecision,
        PolicyCancel,
        PolicyReinstate,
        ClaimFile,
        ClaimReserve,
        ClaimPay,
        ClaimClose,
        PremiumPay,
        ReportExport,
        AuditRead,
        AdminManage,
        BatchRun
    }

    /// <summary>Role-to-permission map enforced in the service layer (the trusted boundary for this client).</summary>
    public static class Authorization
    {
        public const string Admin = "ADMIN";
        public const string Underwriter = "UNDERWRITER";
        public const string Agent = "AGENT";
        public const string Claims = "CLAIMS";
        public const string Billing = "BILLING";

        private static readonly Dictionary<string, HashSet<Permission>> Map = Build();

        public static bool IsAllowed(string role, Permission permission)
        {
            HashSet<Permission> granted;
            return role != null && Map.TryGetValue(role, out granted) && granted.Contains(permission);
        }

        public static void Require(Session session, Permission permission)
        {
            if (session == null) throw new UnauthorizedAccessException("Sign in is required.");
            if (!IsAllowed(session.Role, permission))
            {
                throw new UnauthorizedAccessException("Your role (" + session.Role + ") is not permitted to perform this action.");
            }
        }

        private static Dictionary<string, HashSet<Permission>> Build()
        {
            var map = new Dictionary<string, HashSet<Permission>>();
            map[Admin] = new HashSet<Permission>((Permission[])Enum.GetValues(typeof(Permission)));
            map[Agent] = new HashSet<Permission> { Permission.CustomerWrite, Permission.PolicyQuote, Permission.PolicyBind, Permission.ReportExport };
            map[Underwriter] = new HashSet<Permission>
            {
                Permission.CustomerWrite, Permission.PolicyQuote, Permission.PolicyBind,
                Permission.PolicyReferralDecision, Permission.PolicyCancel, Permission.PolicyReinstate, Permission.ReportExport
            };
            map[Claims] = new HashSet<Permission> { Permission.ClaimFile, Permission.ClaimReserve, Permission.ClaimPay, Permission.ClaimClose, Permission.ReportExport };
            map[Billing] = new HashSet<Permission> { Permission.PremiumPay, Permission.ReportExport };
            return map;
        }
    }
}
