using System;
using System.Collections.Generic;
using NUnit.Framework;

namespace Juahn.V2.Architecture.Tests
{
    public sealed class ArchitectureRecoveryTests
    {
        private sealed class Model : AbstractModel
        {
            protected override void OnInit() => Game.Trace.Add("model start");
            protected override void OnDeinit() => Game.Trace.Add("model stop");
        }

        private sealed class SystemPart : AbstractSystem
        {
            protected override void OnInit()
            {
                Game.Trace.Add("system start");
                if (Game.Fail) throw new InvalidOperationException("startup");
            }
            protected override void OnDeinit()
            {
                Game.Trace.Add("system stop");
                if (Game.FailCleanup) throw new ArgumentException("cleanup");
            }
        }

        private sealed class Game : Architecture<Game>
        {
            internal static readonly List<string> Trace = new List<string>();
            internal static bool Fail, FailCleanup;
            internal static Game Last;

            protected override void Init()
            {
                Last = this;
                Assert.That(Interface, Is.SameAs(this));
                RegisterModel(new Model());
                RegisterSystem(new SystemPart());
            }
        }

        [TestCase(false)]
        [TestCase(true)]
        public void FailedStartupRollsBackAndCanRetry(bool cleanupThrows)
        {
            Game.Trace.Clear();
            Game.Fail = true;
            Game.FailCleanup = cleanupThrows;
            try
            {
                if (cleanupThrows)
                {
                    var error = Assert.Throws<AggregateException>(() => Game.InitArchitecture());
                    Assert.That(error.InnerExceptions[0].Message, Is.EqualTo("startup"));
                    Assert.That(error.InnerExceptions[1].Message, Is.EqualTo("cleanup"));
                }
                else Assert.Throws<InvalidOperationException>(() => Game.InitArchitecture());
                Assert.That(Game.Trace, Is.EqualTo(new[] { "model start", "system start", "system stop", "model stop" }));
                var failed = Game.Last;
                Assert.That(failed.GetModel<Model>(), Is.Null);
                Game.Fail = Game.FailCleanup = false;
                var ready = Game.Interface;
                Assert.That(ready, Is.Not.SameAs(failed));
                Assert.That(ready.GetSystem<SystemPart>().Initialized, Is.True);
                failed.Deinit();
                Assert.That(Game.Interface, Is.SameAs(ready));
            }
            finally
            {
                Game.Fail = Game.FailCleanup = false;
                Game.Last?.Deinit();
            }
        }
    }
}
