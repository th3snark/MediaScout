using System;
using System.Collections;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.Windows.Threading;

namespace MediaScout
{
    /// <summary>
    /// Wraps an observable collection so the UI can bind to it while other threads change it: every change
    /// is applied on, and every <see cref="CollectionChanged"/> notification is raised on, the dispatcher's thread.
    /// </summary>
    /// <typeparam name="TCollection">The wrapped collection's type.</typeparam>
    /// <typeparam name="TItem">The type of its items.</typeparam>
    public class DispatchingCollection<TCollection, TItem> : ICollection<TItem>, INotifyCollectionChanged
        where TCollection : ICollection<TItem>, INotifyCollectionChanged
    {
        private readonly TCollection _inner;

        public DispatchingCollection(TCollection underlyingCollection, Dispatcher dispatcher)
        {
            ArgumentNullException.ThrowIfNull(underlyingCollection);
            ArgumentNullException.ThrowIfNull(dispatcher);

            _inner = underlyingCollection;
            Dispatcher = dispatcher;
            _inner.CollectionChanged += (_, e) => RunOnDispatcher(() => CollectionChanged?.Invoke(this, e));
        }

        /// <summary>The dispatcher whose thread owns this collection's changes and notifications.</summary>
        public Dispatcher Dispatcher { get; }

        /// <summary>Raised on the dispatcher's thread, whichever thread made the change.</summary>
        public event NotifyCollectionChangedEventHandler? CollectionChanged;

        public int Count => _inner.Count;

        public bool IsReadOnly => _inner.IsReadOnly;

        public void Add(TItem item) => RunOnDispatcher(() => _inner.Add(item));

        public void Clear() => RunOnDispatcher(_inner.Clear);

        public bool Remove(TItem item)
        {
            bool removed = false;
            RunOnDispatcher(() => removed = _inner.Remove(item));
            return removed;
        }

        public bool Contains(TItem item) => _inner.Contains(item);

        public void CopyTo(TItem[] array, int arrayIndex) => _inner.CopyTo(array, arrayIndex);

        public IEnumerator<TItem> GetEnumerator() => _inner.GetEnumerator();

        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

        // Runs the action now when already on the dispatcher's thread, otherwise waits for it to run there.
        private void RunOnDispatcher(Action action)
        {
            if (Dispatcher.CheckAccess())
            {
                action();
            }
            else
            {
                Dispatcher.Invoke(action, DispatcherPriority.Send);
            }
        }
    }
}
