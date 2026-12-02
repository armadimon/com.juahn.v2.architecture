using System;
using System.Collections.Generic;
using System.Linq;

namespace Juahn.V2.Architecture
{
    /// <summary>
    /// IArchitecture의 기본 구현. 구체 프로젝트는 이 클래스를 상속하여
    /// Init()에서 Model/System/Utility를 등록한다.
    ///
    /// Layer 3 연동 심(seam):
    /// SetCommandQueue()로 외부 시뮬레이션 커맨드 큐를 주입하면
    /// void ICommand는 즉시 실행되지 않고 큐로 enqueue된다.
    /// 큐가 없으면(null) 기존과 동일하게 즉시 실행한다.
    /// 이 패키지는 ICommandQueue 인터페이스만 정의하며 구현은 게임 측이 제공한다.
    /// </summary>
    public abstract class Architecture<T> : IArchitecture where T : Architecture<T>, new()
    {
        private bool mInited = false;

        public static Action<T> OnRegisterPatch = architecture => { };

        protected static T mArchitecture;

        private static readonly object LifecycleGate = new object();

        public static IArchitecture Interface => GetOrInitialize();

        public static void InitArchitecture() => GetOrInitialize();

        private static T GetOrInitialize()
        {
            lock (LifecycleGate)
            {
                if (mArchitecture != null) return mArchitecture;

                var root = new T();
                // Init hooks may resolve their own architecture on the initializing thread.
                mArchitecture = root;
                var started = new List<ICanInit>();
                try
                {
                    root.Init();
                    OnRegisterPatch?.Invoke(root);
                    foreach (var model in root.mContainer.GetInstancesByType<IModel>())
                        InitializePart(model, started);
                    foreach (var system in root.mContainer.GetInstancesByType<ISystem>())
                        InitializePart(system, started);
                    root.mInited = true;
                    return root;
                }
                catch (Exception startupError)
                {
                    var errors = new List<Exception> { startupError };
                    try { root.OnDeinit(); }
                    catch (Exception error) { errors.Add(error); }
                    for (int i = started.Count - 1; i >= 0; i--)
                    {
                        var part = started[i];
                        try { part.Deinit(); }
                        catch (Exception error) { errors.Add(error); }
                        try { part.Initialized = false; }
                        catch (Exception error) { errors.Add(error); }
                    }
                    root.mContainer.Clear();
                    mArchitecture = null;
                    if (errors.Count > 1) throw new AggregateException(errors);
                    throw;
                }
            }
        }

        private static void InitializePart(ICanInit part, List<ICanInit> started)
        {
            if (part.Initialized) return;
            started.Add(part);
            part.Init();
            part.Initialized = true;
        }

        protected abstract void Init();

        public void Deinit()
        {
            lock (LifecycleGate)
            {
                if (!ReferenceEquals(this, mArchitecture)) return;
                OnDeinit();
                foreach (var system in mContainer.GetInstancesByType<ISystem>().Where(s => s.Initialized))
                    system.Deinit();
                foreach (var model in mContainer.GetInstancesByType<IModel>().Where(m => m.Initialized))
                    model.Deinit();
                mContainer.Clear();
                mInited = false;
                mArchitecture = null;
            }
        }

        protected virtual void OnDeinit()
        {
        }

        private readonly IOCContainer mContainer = new IOCContainer();

        // Layer 3 연동용 외부 커맨드 큐(선택). null이면 즉시 실행.
        private ICommandQueue mCommandQueue;

        /// <summary>
        /// 외부 시뮬레이션 커맨드 큐를 설정한다. null로 설정하면 즉시 실행으로 복귀한다.
        /// </summary>
        public void SetCommandQueue(ICommandQueue commandQueue) => mCommandQueue = commandQueue;

        public void RegisterSystem<TSystem>(TSystem system) where TSystem : ISystem
        {
            system.SetArchitecture(this);
            mContainer.Register<TSystem>(system);

            if (mInited)
            {
                system.Init();
                system.Initialized = true;
            }
        }

        public void RegisterModel<TModel>(TModel model) where TModel : IModel
        {
            model.SetArchitecture(this);
            mContainer.Register<TModel>(model);

            if (mInited)
            {
                model.Init();
                model.Initialized = true;
            }
        }

        public void RegisterUtility<TUtility>(TUtility utility) where TUtility : IUtility =>
            mContainer.Register<TUtility>(utility);

        public TSystem GetSystem<TSystem>() where TSystem : class, ISystem => mContainer.Get<TSystem>();

        public TModel GetModel<TModel>() where TModel : class, IModel => mContainer.Get<TModel>();

        public TUtility GetUtility<TUtility>() where TUtility : class, IUtility => mContainer.Get<TUtility>();

        public TResult SendCommand<TResult>(ICommand<TResult> command) => ExecuteCommand(command);

        public void SendCommand<TCommand>(TCommand command) where TCommand : ICommand => ExecuteCommand(command);

        protected virtual TResult ExecuteCommand<TResult>(ICommand<TResult> command)
        {
            command.SetArchitecture(this);
            return command.Execute();
        }

        protected virtual void ExecuteCommand(ICommand command)
        {
            command.SetArchitecture(this);

            // Layer 3 심: 큐가 있으면 즉시 실행 대신 enqueue.
            if (mCommandQueue != null)
            {
                mCommandQueue.Enqueue(command);
                return;
            }

            command.Execute();
        }

        private readonly TypeEventSystem mTypeEventSystem = new TypeEventSystem();

        public void SendEvent<TEvent>() where TEvent : new() => mTypeEventSystem.Send<TEvent>();

        public void SendEvent<TEvent>(TEvent e) => mTypeEventSystem.Send<TEvent>(e);

        public IUnRegister RegisterEvent<TEvent>(Action<TEvent> onEvent) => mTypeEventSystem.Register<TEvent>(onEvent);

        public void UnRegisterEvent<TEvent>(Action<TEvent> onEvent) => mTypeEventSystem.UnRegister<TEvent>(onEvent);

        public TResult SendQuery<TResult>(IQuery<TResult> query) => DoQuery<TResult>(query);

        protected virtual TResult DoQuery<TResult>(IQuery<TResult> query)
        {
            query.SetArchitecture(this);
            return query.Do();
        }
    }
}
