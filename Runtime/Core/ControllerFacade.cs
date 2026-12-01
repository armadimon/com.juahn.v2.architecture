using System;

namespace Juahn.V2.Architecture
{
    /// <summary>Give a view commands, queries and subscriptions without exposing the architecture itself.</summary>
    public sealed class ControllerFacade
    {
        private readonly IArchitecture _architecture;

        public ControllerFacade(IArchitecture architecture)
        {
            _architecture = architecture ?? throw new ArgumentNullException(nameof(architecture));
        }

        /// <summary>Uses the architecture's configured execution policy for void commands.</summary>
        public void SendCommand<TCommand>(TCommand command) where TCommand : ICommand
            => _architecture.SendCommand(command);

        /// <summary>Reads current state, including only commands that have already executed.</summary>
        public TResult SendQuery<TResult>(IQuery<TResult> query) => _architecture.SendQuery(query);

        public IUnRegister RegisterEvent<TEvent>(Action<TEvent> handler) => _architecture.RegisterEvent(handler);
    }
}
