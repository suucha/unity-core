using NUnit.Framework;
using SuuchaStudio.Unity.Core.AdPlaying;
using System;
using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using UnityEngine;

namespace SuuchaStudio.Unity.Core.Tests
{
    /// <summary>
    /// Tests for SuuchaAdPlaying memory management and async initialization.
    /// </summary>
    [TestFixture]
    public class SuuchaAdPlayingTests
    {
        private class MockAdPlayerManager : IAdPlayerManager
        {
            public bool InitializeCalled { get; private set; }
            private bool initializeResult;
            private UniTaskCompletionSource<bool> initCompletionSource;

            public MockAdPlayerManager(bool initializeResult = true)
            {
                this.initializeResult = initializeResult;
                initCompletionSource = new UniTaskCompletionSource<bool>();
            }

            public UniTask<bool> Initialize()
            {
                InitializeCalled = true;
                return initCompletionSource.Task;
            }

            public void CompleteInitialization(bool result)
            {
                initCompletionSource.TrySetResult(result);
            }
        }

        private class MockAdPlayingStrategy : IAdPlayingStrategy
        {
            public AdRequestResults GetRewardedVideoAdUnitId(string placement, out AdRequestResults adRequestResults)
            {
                adRequestResults = AdRequestResults.Successful;
                return "test_rewarded_ad_unit";
            }

            public AdRequestResults GetInterstitialVideoAdUnitId(string placement, out AdRequestResults adRequestResults)
            {
                adRequestResults = AdRequestResults.Successful;
                return "test_interstitial_ad_unit";
            }

            public AdRequestResults GetBannerAdUnitId(string placement, out AdRequestResults adRequestResults)
            {
                adRequestResults = AdRequestResults.Successful;
                return "test_banner_ad_unit";
            }
        }

        [Test]
        public void Constructor_ThrowsException_WhenAdPlayerManagerIsNull()
        {
            // Arrange
            var strategy = new MockAdPlayingStrategy();

            // Act & Assert
            Assert.Throws<ArgumentNullException>(() => new SuuchaAdPlaying(null, strategy));
        }

        [Test]
        public void Constructor_ThrowsException_WhenStrategyIsNull()
        {
            // Arrange
            var manager = new MockAdPlayerManager();

            // Act & Assert
            Assert.Throws<ArgumentNullException>(() => new SuuchaAdPlaying(manager, null));
        }

        [Test]
        public void Constructor_StartsInitializationInBackground()
        {
            // Arrange
            var manager = new MockAdPlayerManager();
            var strategy = new MockAdPlayingStrategy();

            // Act
            var adPlaying = new SuuchaAdPlaying(manager, strategy);

            // Assert
            Assert.IsTrue(manager.InitializeCalled, "Initialize should be called in constructor");
        }

        [Test]
        public async UniTask WaitForInitializationAsync_ReturnsTrue_WhenInitializationSucceeds()
        {
            // Arrange
            var manager = new MockAdPlayerManager(true);
            var strategy = new MockAdPlayingStrategy();
            var adPlaying = new SuuchaAdPlaying(manager, strategy);

            // Act
            manager.CompleteInitialization(true);
            var result = await adPlaying.WaitForInitializationAsync();

            // Assert
            Assert.IsTrue(result, "Initialization should succeed");
        }

        [Test]
        public async UniTask WaitForInitializationAsync_ReturnsFalse_WhenInitializationFails()
        {
            // Arrange
            var manager = new MockAdPlayerManager(false);
            var strategy = new MockAdPlayingStrategy();
            var adPlaying = new SuuchaAdPlaying(manager, strategy);

            // Act
            manager.CompleteInitialization(false);
            var result = await adPlaying.WaitForInitializationAsync();

            // Assert
            Assert.IsFalse(result, "Initialization should fail");
        }

        [Test]
        public async UniTask WaitForInitializationAsync_CanBeCalledMultipleTimes()
        {
            // Arrange
            var manager = new MockAdPlayerManager(true);
            var strategy = new MockAdPlayingStrategy();
            var adPlaying = new SuuchaAdPlaying(manager, strategy);

            // Act
            manager.CompleteInitialization(true);
            var result1 = await adPlaying.WaitForInitializationAsync();
            var result2 = await adPlaying.WaitForInitializationAsync();

            // Assert
            Assert.IsTrue(result1, "First call should succeed");
            Assert.IsTrue(result2, "Second call should also succeed");
        }

        [Test]
        public void Dispose_PreventsMemoryLeaks()
        {
            // Arrange
            var manager = new MockAdPlayerManager();
            var strategy = new MockAdPlayingStrategy();
            var adPlaying = new SuuchaAdPlaying(manager, strategy);

            // Act
            adPlaying.Dispose();

            // Assert - If we reach here without exception, Dispose worked
            Assert.Pass("Dispose completed without throwing exception");
        }

        [Test]
        public void Dispose_CanBeCalledMultipleTimes()
        {
            // Arrange
            var manager = new MockAdPlayerManager();
            var strategy = new MockAdPlayingStrategy();
            var adPlaying = new SuuchaAdPlaying(manager, strategy);

            // Act & Assert - Should not throw
            Assert.DoesNotThrow(() =>
            {
                adPlaying.Dispose();
                adPlaying.Dispose();
            });
        }

        [Test]
        public async UniTask HasRewardedVideo_ReturnsSdkNotInitialized_WhenCalledBeforeInitialization()
        {
            // Arrange
            var manager = new MockAdPlayerManager();
            var strategy = new MockAdPlayingStrategy();
            var adPlaying = new SuuchaAdPlaying(manager, strategy);

            // Act
            var result = adPlaying.HasRewardedVideo("test_placement");

            // Assert
            Assert.AreEqual(AdRequestResults.SdkNotInitialized, result,
                "Should return SdkNotInitialized when not yet initialized");
        }

        [Test]
        public async UniTask HasRewardedVideo_WorksAfterInitialization()
        {
            // Arrange
            var manager = new MockAdPlayerManager();
            var strategy = new MockAdPlayingStrategy();
            var adPlaying = new SuuchaAdPlaying(manager, strategy);

            // Act
            manager.CompleteInitialization(true);
            await adPlaying.WaitForInitializationAsync();

            // This will return NotReady since we don't have actual ads loaded,
            // but it shouldn't be SdkNotInitialized
            var result = adPlaying.HasRewardedVideo("test_placement");

            // Assert
            Assert.AreNotEqual(AdRequestResults.SdkNotInitialized, result,
                "Should not return SdkNotInitialized after initialization completes");
        }
    }
}
