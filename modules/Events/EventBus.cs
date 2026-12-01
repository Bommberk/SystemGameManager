namespace SystemGameManager.Events;

using System.Diagnostics;

public sealed class EventBus : IEventBus
{
    private readonly object subscriptionsLock = new();
    private readonly Dictionary<Type, List<Delegate>> subscriptions = new();

    public IDisposable Subscribe<TEvent>(Action<TEvent> handler)
        where TEvent : notnull
    {
        ArgumentNullException.ThrowIfNull(handler);

        var eventType = typeof(TEvent);
        lock (subscriptionsLock)
        {
            if (!subscriptions.TryGetValue(eventType, out List<Delegate>? eventSubscriptions))
            {
                eventSubscriptions = new List<Delegate>();
                subscriptions.Add(eventType, eventSubscriptions);
            }

            eventSubscriptions.Add(handler);
        }

        return new Subscription(this, eventType, handler);
    }

    public void Publish<TEvent>(TEvent eventData)
        where TEvent : notnull
    {
        Console.WriteLine($"[EventBus] Event started: {typeof(TEvent).Name}");

        Delegate[] eventSubscriptions;
        lock (subscriptionsLock)
        {
            if (!subscriptions.TryGetValue(typeof(TEvent), out List<Delegate>? registeredSubscriptions))
            {
                return;
            }

            eventSubscriptions = registeredSubscriptions.ToArray();
        }

        foreach (Delegate subscription in eventSubscriptions)
        {
            try
            {
                ((Action<TEvent>)subscription)(eventData);
            }
            catch (Exception exception)
            {
                Trace.TraceError($"Subscriber for event '{typeof(TEvent).FullName}' failed: {exception}");
            }
        }
    }

    private void Unsubscribe(Type eventType, Delegate handler)
    {
        lock (subscriptionsLock)
        {
            if (!subscriptions.TryGetValue(eventType, out List<Delegate>? eventSubscriptions))
            {
                return;
            }

            eventSubscriptions.Remove(handler);
            if (eventSubscriptions.Count == 0)
            {
                subscriptions.Remove(eventType);
            }
        }
    }

    private sealed class Subscription(EventBus eventBus, Type eventType, Delegate handler) : IDisposable
    {
        private EventBus? owner = eventBus;

        public void Dispose()
        {
            Interlocked.Exchange(ref owner, null)?.Unsubscribe(eventType, handler);
        }
    }
}
