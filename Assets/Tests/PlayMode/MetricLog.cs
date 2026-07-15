using System.Collections.Generic;
using System.Globalization;
using NUnit.Framework;
using UnityEngine;

namespace PaddleCoop.Tests
{
    public sealed class MetricLog
    {
        private readonly List<string> entries = new();
        private readonly string testName;

        public MetricLog(string testName)
        {
            this.testName = testName;
        }

        public void Record(string key, double value, string unit)
        {
            entries.Add(FormatLine(key, value.ToString("F6", CultureInfo.InvariantCulture), unit));
        }

        public void Record(string key, string value)
        {
            entries.Add(FormatLine(key, value, "none"));
        }

        public void Flush()
        {
            foreach (var entry in entries)
            {
                Debug.Log(entry);
            }

            entries.Clear();
        }

        private string FormatLine(string key, string value, string unit)
        {
            return $"[METRIC] test={testName} key={key} value={value} unit={unit}";
        }
    }

    public abstract class MetricTestBase
    {
        private MetricLog metricLog;

        protected MetricLog Metrics => metricLog;

        [SetUp]
        public void CreateMetricLog()
        {
            metricLog = new MetricLog(TestContext.CurrentContext.Test.Name);
        }

        [TearDown]
        public void FlushMetrics()
        {
            metricLog.Flush();
        }
    }
}
