# Suucha Unity Core Tests

This directory contains unit tests for the Suucha Unity Core package.

## Test Structure

```
Tests/
├── EditMode/           # Tests that run in Edit Mode (not requiring Play Mode)
│   ├── SuuchaAdPlayingTests.cs
│   ├── LogEventManagerThreadSafetyTests.cs
│   └── LogEventManagerTests.cs
└── com.suucha.core.tests.asmdef
```

## Running Tests

### In Unity Editor

1. Open the Unity Editor
2. Go to **Window > General > Test Runner**
3. Select **EditMode** tab
4. Click **Run All** to run all Edit Mode tests

### Command Line

```bash
# Run Edit Mode tests
Unity.exe -runTests -testPlatform EditMode -projectPath /path/to/project -testResults /path/to/results.xml
```

## Test Coverage

### SuuchaAdPlayingTests
- Constructor validation (null checks)
- Async initialization
- Memory leak prevention (IDisposable)
- SDK state checks

### LogEventManagerThreadSafetyTests
- Thread-safe AddEventInterceptor
- Thread-safe AddEventParameterInterceptor
- Thread-safe AddReporter
- Thread-safe LogEvent
- Concurrent operations

### LogEventManagerTests
- Basic event logging
- Parameter passing
- Duplicate prevention
- Event caching
- Interceptor ordering

## Writing New Tests

When adding new tests, follow these conventions:

1. **Arrange-Act-Assert Pattern**:
   ```csharp
   [Test]
   public async Task SomeTest_ExpectedBehavior()
   {
       // Arrange
       var sut = new SystemUnderTest();

       // Act
       var result = await sut.DoSomething();

       // Assert
       Assert.AreEqual(expected, result);
   }
   ```

2. **Test Naming**: Use `MethodName_Scenario_ExpectedResult` format

3. **Async Tests**: Use `async UniTask` return type for async tests

4. **Thread Safety Tests**: Use multiple threads with CountdownEvent for synchronization
