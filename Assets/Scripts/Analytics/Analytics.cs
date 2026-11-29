using System.Collections.Generic;
using UnityEngine;

namespace CozyShelf.Analytics
{
    /// <summary>Pluggable analytics backend (AppMetrica / Firebase / log-only).</summary>
    public interface IAnalyticsSink
    {
        void Log(string eventName, Dictionary<string, string> parameters);
    }

    /// <summary>
    /// Analytics dispatcher (ТЗ §7). Required events:
    /// level_start, level_complete, level_fail, ad_rewarded_watched, booster_used.
    /// Enable real backends by defining scripting symbols APPMETRICA / FIREBASE
    /// and wiring the SDK calls in the stubs below.
    /// </summary>
    public static class Analytics
    {
        private static readonly List<IAnalyticsSink> Sinks = new List<IAnalyticsSink>();
        private static bool _defaultAdded;

        public static void AddSink(IAnalyticsSink sink)
        {
            if (sink != null) Sinks.Add(sink);
        }

        private static void EnsureDefault()
        {
            if (_defaultAdded) return;
            _defaultAdded = true;
            Sinks.Add(new LogSink());
#if APPMETRICA
            Sinks.Add(new AppMetricaSink());
#endif
#if FIREBASE
            Sinks.Add(new FirebaseSink());
#endif
        }

        public static void Event(string name, Dictionary<string, string> parameters = null)
        {
            EnsureDefault();
            foreach (IAnalyticsSink sink in Sinks) sink.Log(name, parameters);
        }

        public static void Event(string name, params string[] keyValues)
        {
            Dictionary<string, string> p = null;
            if (keyValues != null && keyValues.Length > 0)
            {
                p = new Dictionary<string, string>();
                for (int i = 0; i + 1 < keyValues.Length; i += 2) p[keyValues[i]] = keyValues[i + 1];
            }
            Event(name, p);
        }

        private sealed class LogSink : IAnalyticsSink
        {
            public void Log(string eventName, Dictionary<string, string> parameters)
            {
                string suffix = "";
                if (parameters != null && parameters.Count > 0)
                {
                    var parts = new List<string>();
                    foreach (var kv in parameters) parts.Add(kv.Key + "=" + kv.Value);
                    suffix = " {" + string.Join(", ", parts) + "}";
                }
                Debug.Log("[analytics] " + eventName + suffix);
            }
        }

#if APPMETRICA
        private sealed class AppMetricaSink : IAnalyticsSink
        {
            public void Log(string eventName, Dictionary<string, string> parameters)
            {
                // Wire Yandex AppMetrica here, e.g.:
                // Yandex.AppMetrica.ReportEvent(eventName, parameters);
            }
        }
#endif

#if FIREBASE
        private sealed class FirebaseSink : IAnalyticsSink
        {
            public void Log(string eventName, Dictionary<string, string> parameters)
            {
                // Wire Firebase Analytics here, e.g.:
                // FirebaseAnalytics.LogEvent(eventName, parameterBundle);
            }
        }
#endif
    }
}
