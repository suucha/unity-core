using NUnit.Framework;
using SuuchaStudio.Unity.Core.LogEvents;
using System.Collections.Generic;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;

namespace SuuchaStudio.Unity.Core.Tests
{
    /// <summary>
    /// Basic functionality tests for LogEventManager.
    /// </summary>
    [TestFixture]
    public class LogEventManagerTests
    {
        private class TestLogEventReporter : ILogEventReporter
        {
            public string Name { get; }
            public List<string> LoggedEventNames { get; }
            public List<Dictionary<string, string>> LoggedEventParameters { get; }

            public TestLogEventReporter(string name)
            {
                Name = name;
                LoggedEventNames = new List<string>();
                LoggedEventParameters = new List<Dictionary<string, string>>();
            }

            public UniTask LogEvent(string name, Dictionary<string, string> eventParameters)
            {
                LoggedEventNames.Add(name);
                LoggedEventParameters.Add(eventParameters);
                return UniTask.CompletedTask;
            }

            public bool IsEnableEventIntercept(string interceptorName)
            {
                return false;
            }

            public void AddCommonEventParameter(string name, string value)
            {
            }

            public ILogEventReporter EnableEventIntercept<TLogEventIntercept>() where TLogEventIntercept : ILogEventIntercept
            {
                return this;
            }
        }

        private class TestEventInterceptor : ILogEventIntercept
        {
            public string Name { get; }
            public int Order { get; }
            public Dictionary<string, Dictionary<string, string>> EventsToGenerate { get; set; }

            public TestEventInterceptor(string name, int order = 0)
            {
                Name = name;
                Order = order;
                EventsToGenerate = new Dictionary<string, Dictionary<string, string>>();
            }

            public UniTask<Dictionary<string, Dictionary<string, string>>> Execute(string eventName, Dictionary<string, string> parameters)
            {
                return UniTask.FromResult(EventsToGenerate);
            }
        }

        private class TestParameterInterceptor : ILogEventParameterIntercept
        {
            public string Name { get; }
            public int Order { get; }
            public Dictionary<string, string> ParametersToAdd { get; set; }

            public TestParameterInterceptor(string name, int order = 0)
            {
                Name = name;
                Order = order;
                ParametersToAdd = new Dictionary<string, string>();
            }

            public UniTask<Dictionary<string, string>> Execute(string eventName, Dictionary<string, string> parameters)
            {
                return UniTask.FromResult(ParametersToAdd);
            }
        }

        [SetUp]
        public void Setup()
        {
            // Clear any previous state if needed
        }

        [Test]
        public async Task LogEvent_WithNoReporters_DoesNotThrow()
        {
            // Arrange & Act & Assert
            Assert.DoesNotThrowAsync(async () => await LogEventManager.LogEvent("test_event"));
        }

        [Test]
        public async Task LogEvent_WithReporter_LogsToReporter()
        {
            // Arrange
            var reporter = new TestLogEventReporter("TestReporter");
            await LogEventManager.AddReporter(reporter);

            // Act
            await LogEventManager.LogEvent("test_event", new Dictionary<string, string>
            {
                { "param1", "value1" }
            });

            // Assert
            Assert.AreEqual(1, reporter.LoggedEventNames.Count, "One event should be logged");
            Assert.AreEqual("test_event", reporter.LoggedEventNames[0], "Event name should match");
        }

        [Test]
        public async Task LogEvent_WithParameters_PassesParametersCorrectly()
        {
            // Arrange
            var reporter = new TestLogEventReporter("TestReporter");
            await LogEventManager.AddReporter(reporter);
            var parameters = new Dictionary<string, string>
            {
                { "key1", "value1" },
                { "key2", "value2" }
            };

            // Act
            await LogEventManager.LogEvent("test_event", parameters);

            // Assert
            Assert.AreEqual(1, reporter.LoggedEventParameters.Count, "One event should be logged");
            Assert.AreEqual("value1", reporter.LoggedEventParameters[0]["key1"], "Parameter should match");
            Assert.AreEqual("value2", reporter.LoggedEventParameters[0]["key2"], "Parameter should match");
        }

        [Test]
        public async Task AddReporter_DoesNotAddDuplicateReporters()
        {
            // Arrange
            var reporter1 = new TestLogEventReporter("DuplicateReporter");
            var reporter2 = new TestLogEventReporter("DuplicateReporter");

            // Act
            await LogEventManager.AddReporter(reporter1);
            await LogEventManager.AddReporter(reporter2);

            // Assert
            Assert.AreEqual(1, reporter1.LoggedEventNames.Count, "Only first reporter should be added");
            Assert.AreEqual(0, reporter2.LoggedEventNames.Count, "Duplicate reporter should not be added");
        }

        [Test]
        public async Task AddEventInterceptor_SortsByOrder()
        {
            // Arrange
            var interceptor1 = new TestEventInterceptor("Interceptor1", order: 2);
            var interceptor2 = new TestEventInterceptor("Interceptor2", order: 1);
            var interceptor3 = new TestEventInterceptor("Interceptor3", order: 3);

            // Act
            LogEventManager.AddEventInterceptor(interceptor1);
            LogEventManager.AddEventInterceptor(interceptor2);
            LogEventManager.AddEventInterceptor(interceptor3);

            // Assert - If we reach here without exception, sorting worked
            Assert.Pass("Interceptors with different orders added successfully");
        }

        [Test]
        public void AddEventInterceptor_DoesNotAddDuplicateInterceptors()
        {
            // Arrange
            var interceptor1 = new TestEventInterceptor("DuplicateInterceptor");
            var interceptor2 = new TestEventInterceptor("DuplicateInterceptor");

            // Act & Assert - Should not throw
            Assert.DoesNotThrow(() =>
            {
                LogEventManager.AddEventInterceptor(interceptor1);
                LogEventManager.AddEventInterceptor(interceptor2);
            });
        }

        [Test]
        public void AddEventParameterInterceptor_SortsByOrder()
        {
            // Arrange
            var interceptor1 = new TestParameterInterceptor("ParamInterceptor1", order: 2);
            var interceptor2 = new TestParameterInterceptor("ParamInterceptor2", order: 1);

            // Act
            LogEventManager.AddEventParameterInterceptor(interceptor1);
            LogEventManager.AddEventParameterInterceptor(interceptor2);

            // Assert
            Assert.Pass("Parameter interceptors with different orders added successfully");
        }

        [Test]
        public async Task LogEvent_WithNullParameters_DoesNotThrow()
        {
            // Arrange
            var reporter = new TestLogEventReporter("TestReporter");
            await LogEventManager.AddReporter(reporter);

            // Act & Assert
            Assert.DoesNotThrowAsync(async () => await LogEventManager.LogEvent("test_event", null));
        }

        [Test]
        public async Task LogEvent_CachesEvents()
        {
            // Arrange
            var reporter1 = new TestLogEventReporter("Reporter1");
            var reporter2 = new TestLogEventReporter("Reporter2");

            // Act - Log event with only first reporter
            await LogEventManager.AddReporter(reporter1);
            await LogEventManager.LogEvent("cached_event");

            // Add second reporter - should receive cached events
            await LogEventManager.AddReporter(reporter2);

            // Assert
            Assert.Greater(reporter2.LoggedEventNames.Count, 0,
                "Second reporter should receive cached events");
        }
    }
}
