using System.Collections.Generic;
using NUnit.Framework;

namespace Juahn.V2.Architecture.Tests
{
    public sealed class ControllerFacadeTests
    {
        private sealed class Counter : AbstractModel
        {
            public int Value;
            protected override void OnInit() { }
        }

        private sealed class Game : Architecture<Game>
        {
            protected override void Init() => RegisterModel(new Counter());
        }

        private sealed class Increment : AbstractCommand
        {
            protected override void OnExecute() => this.SendEvent(++this.GetModel<Counter>().Value);
        }

        private sealed class Count : AbstractQuery<int>
        {
            protected override int OnDo() => this.GetModel<Counter>().Value;
        }

        private sealed class TestQueue : ICommandQueue
        {
            private readonly Queue<ICommand> _pending = new Queue<ICommand>();
            public void Enqueue(ICommand command) => _pending.Enqueue(command);
            public void RunNext() => _pending.Dequeue().Execute();
        }

        [TestCase(false)]
        [TestCase(true)]
        public void ViewObservesChangesOnlyWhenTheCommandRuns(bool deferred)
        {
            var game = (Game)Game.Interface;
            try
            {
                var view = new ControllerFacade(game);
                var queue = new TestQueue();
                if (deferred) game.SetCommandQueue(queue);
                var notifications = new List<int>();
                var subscription = view.RegisterEvent<int>(notifications.Add);
                view.SendCommand(new Increment());

                if (deferred)
                {
                    Assert.That(view.SendQuery(new Count()), Is.Zero);
                    Assert.That(notifications, Is.Empty);
                    queue.RunNext();
                }
                Assert.That(view.SendQuery(new Count()), Is.EqualTo(1));
                Assert.That(notifications, Is.EqualTo(new[] { 1 }));

                subscription.UnRegister();
                view.SendCommand(new Increment());
                if (deferred) queue.RunNext();
                Assert.That(view.SendQuery(new Count()), Is.EqualTo(2));
                Assert.That(notifications, Has.Count.EqualTo(1));
            }
            finally { game.Deinit(); }
        }
    }
}
