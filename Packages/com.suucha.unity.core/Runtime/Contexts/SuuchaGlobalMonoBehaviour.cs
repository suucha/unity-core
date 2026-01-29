using Cysharp.Threading.Tasks;
using SuuchaStudio.Unity.Core.Ioc;
using SuuchaStudio.Unity.Core.Ioc.Zenject;
using SuuchaStudio.Unity.Core.LogEvents;
using SuuchaStudio.Unity.Core.Logging;
using SuuchaStudio.Unity.Core.Storages;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEngine;

namespace SuuchaStudio.Unity.Core
{
    internal class SuuchaGlobalMonoBehaviour : SuuchaMonoBehaviourBase
    {
        internal static SuuchaGlobalMonoBehaviour Global { get; set; }
        internal Suucha Suucha { get; set; }
        internal static GameObject GameObject { get; set; }
        bool isInTick = false;

        // Store types that need initialization after IOC is ready
        private static readonly List<Type> pendingInitTypes = new List<Type>();
        private static bool iocInitialized = false;
        private static readonly object initLock = new object();
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Init()
        {
            GameObject = new GameObject("SuuchaGlobalMonoBehaviour");
            DontDestroyOnLoad(GameObject);
            Global = GameObject.AddComponent<SuuchaGlobalMonoBehaviour>();

            // Scan for IAfterSuuchaInit types and store them
            var assemblies = AppDomain.CurrentDomain.GetAssemblies();
            foreach (var assembly in assemblies)
            {
                try
                {
                    var types = assembly.GetTypes();
                    foreach (var type in types)
                    {
                        if (typeof(IAfterSuuchaInit).IsAssignableFrom(type) && !type.IsInterface && !type.IsAbstract)
                        {
                            lock (initLock)
                            {
                                pendingInitTypes.Add(type);
                            }
                        }
                    }
                }
                catch (Exception ex)
                {
                    UnityEngine.Debug.LogWarning($"[Suucha] Failed to scan assembly {assembly.GetName().Name}: {ex.Message}");
                }
            }

            // Try to initialize if IOC is ready
            TryExecutePendingInitializations();

            try
            {
                Global.Logger.LogDebug($"App started.");
                LogEventManager.LogEvent(SuuchaEventNames.AppStart).GetAwaiter().GetResult();
            }
            catch (Exception ex)
            {
                Global.Logger.LogError($"Log event {SuuchaEventNames.AppStart} failed, Error: ${ex.Message}");
            }

            Global.Logger.LogDebug("Suucha inited.");
        }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void InitIoc()
        {
            UnityEngine.Debug.Log("[SuuchaGlobalMonoBehaviour] DEBUG InitIoc started.");
            var zenjectContainer = new ZenjectContainer();
            zenjectContainer.Build();
            IocContainer.SetContainer(zenjectContainer);
            IocContainer.Register<SuuchaStudio.Unity.Core.Logging.ILogger, UnityLogger>(life: LifeStyle.Transient);
            IocContainer.Register<ILocalStorage, UnityLocalStorage>();

            // Mark IOC as initialized and execute pending initializations
            lock (initLock)
            {
                iocInitialized = true;
            }

            TryExecutePendingInitializations();
        }

        /// <summary>
        /// Attempts to execute pending IAfterSuuchaInit initializations using the IOC container.
        /// This method is safe to call multiple times - it will only execute initialization once.
        /// </summary>
        internal static void TryExecutePendingInitializations()
        {
            lock (initLock)
            {
                if (!iocInitialized || pendingInitTypes.Count == 0)
                {
                    return;
                }

                UnityEngine.Debug.Log($"[Suucha] Executing {pendingInitTypes.Count} pending IAfterSuuchaInit initializations");

                // Execute each initialization using IOC container
                foreach (var type in pendingInitTypes)
                {
                    try
                    {
                        // Try to resolve from IOC container first
                        object instance;
                        if (IocContainer.TryResolve(type, out instance))
                        {
                            UnityEngine.Debug.Log($"[Suucha] Resolved {type.FullName} from IOC container");
                        }
                        else
                        {
                            // Fallback to Activator.CreateInstance if not registered in IOC
                            UnityEngine.Debug.LogWarning($"[Suucha] {type.FullName} not registered in IOC container, using Activator.CreateInstance");
                            instance = Activator.CreateInstance(type);
                        }

                        var init = instance as IAfterSuuchaInit;
                        init?.Execute();
                    }
                    catch (Exception ex)
                    {
                        Global?.Logger.LogError($"Execute IAfterSuuchaInit(type name: {type.FullName}) error: {ex.Message}");
                    }
                }

                // Clear the list
                pendingInitTypes.Clear();
            }
        }
        internal T AddComponent<T>()
            where T : Component
        {
            return GameObject.AddComponent<T>();
        }
        void Start()
        {
            InvokeRepeating("Tick", 0, 0.02f);
        }
        // Update is called once per frame
        void Update()
        {
            LoomUpdate();
        }
        void OnApplicationQuit()
        {

        }
        void OnApplicationPause(bool pauseStatus)
        {
            if (pauseStatus)
            {
                Logger.LogWarning("Into background.");
                if (Suucha != null)
                {
                    //Suucha.ApplicationPauseHandler?.Invoke();
                }
            }
        }
        async UniTask Tick()
        {
            if (isInTick)
            {
                return;
            }
            isInTick = true;
            await TimesTaskManager.Tick();
            isInTick = false;
        }
        #region loom
        internal struct DelayedQueueItem
        {
            public float time;
            public Action action;
        }
        private readonly List<Action> actions = new List<Action>();
        private readonly List<DelayedQueueItem> delayed = new List<DelayedQueueItem>();
        readonly List<DelayedQueueItem> currentDelayed = new List<DelayedQueueItem>();
        internal void QueueOnMainThread(Action action)
        {
            QueueOnMainThread(action, 0f);
        }
        internal void QueueOnMainThread(Action action, float time)
        {
            Logger.LogDebug($"QueueOnMainThread entered.");
            if (time != 0)
            {
                lock (delayed)
                {
                    delayed.Add(new DelayedQueueItem { time = Time.time + time, action = action });
                }
            }
            else
            {
                lock (actions)
                {
                    actions.Add(action);
                }
            }
        }
        readonly List<Action> currentActions = new List<Action>();

        // Update is called once per frame
        void LoomUpdate()
        {
            lock (actions)
            {
                currentActions.Clear();
                currentActions.AddRange(actions);
                actions.Clear();
            }
            foreach (var a in currentActions)
            {
                a();
            }
            lock (delayed)
            {
                currentDelayed.Clear();
                if (delayed != null)
                {
                    currentDelayed.AddRange(delayed.Where(d => d.time <= Time.time));
                    foreach (var item in currentDelayed)
                        delayed.Remove(item);
                }
            }
            foreach (var delayed in currentDelayed)
            {
                delayed.action();
            }
        }
        #endregion
    }
}
