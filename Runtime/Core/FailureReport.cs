using System;
using AlmediaSDK.Bridge;

namespace AlmediaSDK
{
    internal static class FailureReport
    {
        private const string Tag = "Almedia.Unity";

        internal static void Bug(string message, Exception e) => Bug(message, e.GetType().FullName, Describe(e));

        internal static void Bug(string message, string errorClass, string detail)
            => Report("bug", message, errorClass, detail);

        internal static void HostCallback(string message, Exception e)
            => Report("host_callback", message, e.GetType().FullName, Describe(e));

        private static void Report(string kind, string message, string errorClass, string detail)
        {
            if (NativeBridgeFactory.TryReportFailure(kind, Tag, message ?? "", errorClass ?? "", detail ?? "")) return;
            AlmediaLog.Error($"{message}: {errorClass}: {detail}");
        }

        private static string Describe(Exception e)
            => string.IsNullOrEmpty(e.StackTrace) ? e.Message : $"{e.Message}\n{e.StackTrace}";
    }
}
