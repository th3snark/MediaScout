using System;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.Threading;
using System.Windows.Threading;
using Xunit;

namespace MediaScout.Tests
{
    public class DispatchingCollectionTests
    {
        // Runs a dispatcher on its own thread (standing in for the UI thread) for the duration of a test.
        private sealed class DispatcherThread : IDisposable
        {
            private readonly Thread _thread;

            public Dispatcher Dispatcher { get; }

            public int ThreadId => _thread.ManagedThreadId;

            public DispatcherThread()
            {
                Dispatcher? created = null;
                using ManualResetEventSlim ready = new();
                _thread = new Thread(() =>
                {
                    created = Dispatcher.CurrentDispatcher;
                    ready.Set();
                    Dispatcher.Run();
                })
                { IsBackground = true };
                _thread.SetApartmentState(ApartmentState.STA);
                _thread.Start();
                ready.Wait();
                Dispatcher = created!;
            }

            public void Dispose()
            {
                Dispatcher.InvokeShutdown();
                _thread.Join();
            }
        }

        [Fact]
        public void ChangesMadeOffTheDispatcherThreadAreAppliedAndAnnouncedOnIt()
        {
            using DispatcherThread ui = new();
            ObservableCollection<string> inner = [];
            DispatchingCollection<ObservableCollection<string>, string> sut = new(inner, ui.Dispatcher);

            int? notifiedOn = null;
            NotifyCollectionChangedAction? action = null;
            sut.CollectionChanged += (_, e) =>
            {
                notifiedOn = Environment.CurrentManagedThreadId;
                action = e.Action;
            };

            sut.Add("one");

            Assert.Equal(["one"], inner);
            Assert.Equal(ui.ThreadId, notifiedOn);
            Assert.Equal(NotifyCollectionChangedAction.Add, action);
        }

        [Fact]
        public void RemoveReportsWhetherTheItemWasThere()
        {
            using DispatcherThread ui = new();
            ObservableCollection<string> inner = ["a", "b"];
            DispatchingCollection<ObservableCollection<string>, string> sut = new(inner, ui.Dispatcher);

            Assert.True(sut.Remove("a"));
            Assert.False(sut.Remove("a"));
            Assert.Equal(["b"], inner);
        }

        [Fact]
        public void ClearEmptiesTheWrappedCollection()
        {
            using DispatcherThread ui = new();
            ObservableCollection<int> inner = [1, 2, 3];
            DispatchingCollection<ObservableCollection<int>, int> sut = new(inner, ui.Dispatcher);

            sut.Clear();

            Assert.Empty(inner);
            Assert.Empty(sut);
        }

        [Fact]
        public void ReadsPassStraightThroughToTheWrappedCollection()
        {
            using DispatcherThread ui = new();
            ObservableCollection<string> inner = ["x", "y"];
            DispatchingCollection<ObservableCollection<string>, string> sut = new(inner, ui.Dispatcher);

            Assert.Equal(2, sut.Count);
            Assert.Contains("y", sut);
            Assert.False(sut.IsReadOnly);
            Assert.Equal(["x", "y"], sut);

            string[] copy = new string[3];
            sut.CopyTo(copy, 1);
            Assert.Equal([null, "x", "y"], copy);
        }

        [Fact]
        public void ChangesMadeOnTheDispatcherThreadAreNotQueued()
        {
            using DispatcherThread ui = new();
            ObservableCollection<string> inner = [];
            DispatchingCollection<ObservableCollection<string>, string> sut = new(inner, ui.Dispatcher);
            int notifications = 0;
            sut.CollectionChanged += (_, _) => notifications++;

            // From the dispatcher's own thread the change and its notification both finish before Add returns.
            ui.Dispatcher.Invoke(() =>
            {
                sut.Add("on-ui");
                Assert.Equal(1, notifications);
            });

            Assert.Equal(["on-ui"], inner);
        }
    }
}
