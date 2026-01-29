using NUnit.Framework;
using SuuchaStudio.Unity.Core.LogEvents;
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;

namespace SuuchaStudio.Unity.Core.Tests
{
    /// <summary>
    /// Tests for LogEventManager thread safety.
    /// </summary>
    [TestFixture]
    public class LogEventManagerThreadSafetyTests
    {
        private class MockLogEventReporter : ILogEventReporter
        {
            public string Name { get; }
            public int LogEventCount { get; private set; }
            private readonly object lockObj = new object();

            public MockLogEventReporter(string name)
            {
                Name = name;
            }

            public UniTask LogEvent(string name, Dictionary<string, string> eventParameters)
            {
                lock (lockObj)
                {
                    LogEventCount++;
                }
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

        private class MockEventInterceptor : ILogEventIntercept
        {
            public string Name { get; }
            public int Order { get; }

            public MockEventInterceptor(string name, int order = 0)
            {
                Name = name;
                Order = order;
            }

            public UniTask<Dictionary<string, Dictionary<string, string>>> Execute(string eventName, Dictionary<string, string> parameters)
            {
                var result = new Dictionary<string, Dictionary<string, string>>();
                return UniTask.FromResult(result);
            }
        }

        private class MockParameterInterceptor : ILogEventParameterIntercept
        {
            public string Name { get; }
            public int Order { get; }

            public MockParameterInterceptor(string name, int order = 0)
            {
                Name = name;
                Order = order;
            }

            public UniTask<Dictionary<string, string>> Execute(string eventName, Dictionary<string, string> parameters)
            {
                return UniTask.FromResult(new Dictionary<string, string>());
            }
        }

        [Test]
        public void AddEventInterceptor_IsThreadSafe()
        {
            // Arrange
            const int threadCount = 10;
            const int interceptorsPerThread = 10;
            var exceptions = new System.Collections.Concurrent.ConcurrentBag<Exception>();

            // Act
            var threads = new Thread[threadCount];
            for (int i = 0; i < threadCount; i++)
            {
                int threadId = i;
                threads[i] = new Thread(() =>
                {
                    try
                    {
                        for (int j = 0; j < interceptorsPerThread; j++)
                        {
                            var interceptor = new MockEventInterceptor($"Interceptor_{threadId}_{j}");
                            LogEventManager.AddEventInterceptor(interceptor);
                        }
                    }
                    catch (Exception ex)
                    {
                        exceptions.Add(ex);
                    }
                });
                threads[i].Start();
            }

            foreach (var thread in threads)
            {
                thread.Join(5000); // 5 second timeout
            }

            // Assert
            Assert.IsEmpty(exceptions, "No exceptions should be thrown during concurrent AddEventInterceptor calls");
        }

        [Test]
        public void AddEventParameterInterceptor_IsThreadSafe()
        {
            // Arrange
            const int threadCount = 10;
            const int interceptorsPerThread = 10;
            var exceptions = new System.Collections.Concurrent.ConcurrentBag<Exception>();

            // Act
            var threads = new Thread[threadCount];
            for (int i = 0; i < threadCount; i++)
            {
                int threadId = i;
                threads[i] = new Thread(() =>
                {
                    try
                    {
                        for (int j = 0; j < interceptorsPerThread; j++)
                        {
                            var interceptor = new MockParameterInterceptor($"ParameterInterceptor_{threadId}_{j}");
                            LogEventManager.AddEventParameterInterceptor(interceptor);
                        }
                    }
                    catch (Exception ex)
                    {
                        exceptions.Add(ex);
                    }
                });
                threads[i].Start();
            }

            foreach (var thread in threads)
            {
                thread.Join(5000); // 5 second timeout
            }

            // Assert
            Assert.IsEmpty(exceptions, "No exceptions should be thrown during concurrent AddEventParameterInterceptor calls");
        }

        [Test]
        public void AddReporter_IsThreadSafe()
        {
            // Arrange
            const int threadCount = 10;
            const int reportersPerThread = 5;
            var exceptions = new System.Collections.Concurrent.ConcurrentBag<Exception>();

            // Act
            var threads = new Thread[threadCount];
            var countdown = new CountdownEvent(threadCount);

            for (int i = 0; i < threadCount; i++)
            {
                int threadId = i;
                threads[i] = new Thread(async () =>
                {
                    try
                    {
                        countdown.Signal();
                        countdown.Wait(); // Synchronize start

                        for (int j = 0; j < reportersPerThread; j++)
                        {
                            var reporter = new MockLogEventReporter($"Reporter_{threadId}_{j}");
                            await LogEventManager.AddReporter(reporter);
                        }
                    }
                    catch (Exception ex)
                    {
                        exceptions.Add(ex);
                    }
                });
                threads[i].Start();
            }

            foreach (var thread in threads)
            {
                thread.Join(10000); // 10 second timeout
            }

            // Assert
            Assert.IsEmpty(exceptions, "No exceptions should be thrown during concurrent AddReporter calls");
        }

        [Test]
        public async Task LogEvent_IsThreadSafe()
        {
            // Arrange
            const int threadCount = 10;
            const int eventsPerThread = 20;
            var reporter = new MockLogEventReporter("TestReporter");
            await LogEventManager.AddReporter(reporter);
            var exceptions = new System.Collections.Concurrent.ConcurrentBag<Exception>();
            var countdown = new CountdownEvent(threadCount);

            // Act
            var threads = new Thread[threadCount];
            for (int i = 0; i < threadCount; i++)
            {
                int threadId = i;
                threads[i] = new Thread(async () =>
                {
                    try
                    {
                        countdown.Signal();
                        countdown.Wait(); // Synchronize start

                        for (int j = 0; j < eventsPerThread; j++)
                        {
                            var parameters = new Dictionary<string, string>
                            {
                                { "thread", threadId.ToString() },
                                { "index", j.ToString() }
                            };
                            await LogEventManager.LogEvent($"test_event_{threadId}_{j}", parameters);
                        }
                    }
                    catch (Exception ex)
                    {
                        exceptions.Add(ex);
                    }
                });
                threads[i].Start();
            }

            foreach (var thread in threads)
            {
                thread.Join(15000); // 15 second timeout
            }

            // Assert
            Assert.IsEmpty(exceptions, "No exceptions should be thrown during concurrent LogEvent calls");
            Assert.AreEqual(threadCount * eventsPerThread, reporter.LogEventCount,
                "All events should be logged");
        }

        [Test]
        public async Task ConcurrentLogEventAndAddReporter_IsThreadSafe()
        {
            // Arrange
            const int logThreadCount = 5;
            const int reporterThreadCount = 5;
            const int eventsPerThread = 10;
            var exceptions = new System.Collections.Concurrent.ConcurrentBag<Exception>();
            var allThreadsStarted = new CountdownEvent(logThreadCount + reporterThreadCount);
            var initialReporter = new MockLogEventReporter("InitialReporter");
            await LogEventManager.AddReporter(initialReporter);

            // Act - LogEvent threads
            var logThreads = new Thread[logThreadCount];
            for (int i = 0; i < logThreadCount; i++)
            {
                int threadId = i;
                logThreads[i] = new Thread(async () =>
                {
                    try
                    {
                        allThreadsStarted.Signal();
                        allThreadsStarted.Wait(); // Synchronize start

                        for (int j = 0; j < eventsPerThread; j++)
                        {
                            var parameters = new Dictionary<string, string>
                            {
                                { "thread", $"log_{threadId}" },
                                { "index", j.ToString() }
                            };
                            await LogEventManager.LogEvent($"event_{threadId}_{j}", parameters);
                        }
                    }
                    catch (Exception ex)
                    {
                        exceptions.Add(ex);
                    }
                });
                logThreads[i].Start();
            }

            // Act - AddReporter threads
            var reporterThreads = new Thread[reporterThreadCount];
            for (int i = 0; i < reporterThreadCount; i++)
            {
                int threadId = i;
                reporterThreads[i] = new Thread(async () =>
                {
                    try
                    {
                        allThreadsStarted.Signal();
                        allThreadsStarted.Wait(); // Synchronize start

                        for (int j = 0; j < 3; j++)
                        {
                            var reporter = new MockLogEventReporter($"Reporter_{threadId}_{j}");
                            await LogEventManager.AddReporter(reporter);
                            await Task.Delay(10); // Small delay
                        }
                    }
                    catch (Exception ex)
                    {
                        exceptions.Add(ex);
                    }
                });
                reporterThreads[i].Start();
            }

            // Wait for all threads
            foreach (var thread in logThreads)
            {
                thread.Join(15000);
            }
            foreach (var thread in reporterThreads)
            {
                thread.Join(15000);
            }

            // Assert
            Assert.IsEmpty(exceptions, "No exceptions should be thrown during mixed concurrent operations");
        }
    }
}
