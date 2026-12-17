using System.Security.AccessControl;
using System.Security.Principal;

namespace InsomniaWatch.Services;

/// <summary>
/// Zapewnia działanie jednej instancji aplikacji i pozwala przywołać okno z nowej próby uruchomienia.
/// </summary>
public sealed class SingleInstanceGuard : IDisposable
{
    private const string MutexName = @"Local\InsomniaWatch_SingleInstance_Mutex";
    private const string ShowWindowEventName = @"Local\InsomniaWatch_ShowWindow_Event";

    private readonly object _syncLock = new();
    private Mutex? _mutex;
    private EventWaitHandle? _showWindowEvent;
    private ManualResetEventSlim? _stopEvent;
    private Thread? _listenerThread;
    private bool _ownsMutex;
    private int _disposed;
    private bool _handlesDisposed;

    public bool IsPrimaryInstance { get; }

    public SingleInstanceGuard(bool replaceExisting)
    {
        try
        {
            _mutex = new Mutex(initiallyOwned: false, MutexName, out _);

            int waitMs = replaceExisting ? 4000 : 0;
            try
            {
                _ownsMutex = _mutex.WaitOne(waitMs, exitContext: false);
            }
            catch (AbandonedMutexException)
            {
                _ownsMutex = true;
            }
        }
        catch (UnauthorizedAccessException)
        {
            // Istniejąca instancja działa z innymi uprawnieniami (np. administratora).
            _ownsMutex = false;
        }

        IsPrimaryInstance = _ownsMutex;

        if (IsPrimaryInstance)
        {
            _showWindowEvent = CreateOrOpenShowWindowEvent();
        }
        else
        {
            SignalExistingInstance();
        }
    }

    public void StartActivationListener(Action onActivationRequested)
    {
        ArgumentNullException.ThrowIfNull(onActivationRequested);

        lock (_syncLock)
        {
            ObjectDisposedException.ThrowIf(Volatile.Read(ref _disposed) != 0, this);

            if (!IsPrimaryInstance || _showWindowEvent is null || _listenerThread is not null)
            {
                return;
            }

            var showEvent = _showWindowEvent;
            var stopEvent = new ManualResetEventSlim(false);
            _stopEvent = stopEvent;
            var handles = new WaitHandle[] { showEvent, stopEvent.WaitHandle };

            var listenerThread = new Thread(() =>
            {
                try
                {
                    while (Volatile.Read(ref _disposed) == 0)
                    {
                        int signaled = WaitHandle.WaitAny(handles);
                        if (signaled != 0 || Volatile.Read(ref _disposed) != 0)
                        {
                            break;
                        }

                        try
                        {
                            onActivationRequested();
                        }
                        catch
                        {
                            // Okno mogło zostać zamknięte w trakcie wywołania.
                        }
                    }
                }
                catch (ObjectDisposedException)
                {
                }
                catch (AbandonedMutexException)
                {
                }
                finally
                {
                    bool shouldDisposeHandles;
                    lock (_syncLock)
                    {
                        shouldDisposeHandles = _disposed != 0 && !_handlesDisposed;
                        if (shouldDisposeHandles)
                        {
                            _handlesDisposed = true;
                        }
                    }

                    if (shouldDisposeHandles)
                    {
                        stopEvent.Dispose();
                        showEvent.Dispose();
                    }
                }
            })
            {
                IsBackground = true,
                Name = "InsomniaWatch.SingleInstanceListener"
            };

            _listenerThread = listenerThread;
            listenerThread.Start();
        }
    }

    private static EventWaitHandle? CreateOrOpenShowWindowEvent()
    {
        var security = CreateShowWindowEventSecurity();
        try
        {
            var handle = EventWaitHandleAcl.Create(
                initialState: false,
                EventResetMode.AutoReset,
                ShowWindowEventName,
                out bool createdNew,
                security);

            if (!createdNew)
            {
                try
                {
                    handle.SetAccessControl(security);
                }
                catch (UnauthorizedAccessException)
                {
                }
            }

            return handle;
        }
        catch (UnauthorizedAccessException)
        {
            try
            {
                return EventWaitHandleAcl.OpenExisting(
                    ShowWindowEventName,
                    EventWaitHandleRights.Modify | EventWaitHandleRights.Synchronize);
            }
            catch (WaitHandleCannotBeOpenedException)
            {
                try
                {
                    return EventWaitHandleAcl.Create(
                        initialState: false,
                        EventResetMode.AutoReset,
                        ShowWindowEventName,
                        out _,
                        security);
                }
                catch (UnauthorizedAccessException)
                {
                    return null;
                }
            }
            catch (UnauthorizedAccessException)
            {
                return null;
            }
        }
    }

    private static EventWaitHandleSecurity CreateShowWindowEventSecurity()
    {
        var security = new EventWaitHandleSecurity();
        security.AddAccessRule(new EventWaitHandleAccessRule(
            new SecurityIdentifier(WellKnownSidType.LocalSystemSid, null),
            EventWaitHandleRights.FullControl,
            AccessControlType.Allow));
        security.AddAccessRule(new EventWaitHandleAccessRule(
            new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid, null),
            EventWaitHandleRights.FullControl,
            AccessControlType.Allow));

        using var identity = WindowsIdentity.GetCurrent();
        if (identity.User is SecurityIdentifier userSid)
        {
            security.AddAccessRule(new EventWaitHandleAccessRule(
                userSid,
                EventWaitHandleRights.Modify | EventWaitHandleRights.Synchronize,
                AccessControlType.Allow));
        }

        return security;
    }

    private static void SignalExistingInstance()
    {
        try
        {
            using var existingEvent = EventWaitHandleAcl.OpenExisting(
                ShowWindowEventName,
                EventWaitHandleRights.Modify);
            existingEvent.Set();
        }
        catch (WaitHandleCannotBeOpenedException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
    }

    public void Dispose()
    {
        ManualResetEventSlim? stopEvent;
        EventWaitHandle? showEvent;
        Thread? listenerThread;
        Mutex? mutex;
        bool ownsMutex;

        lock (_syncLock)
        {
            if (_disposed != 0)
            {
                return;
            }

            Volatile.Write(ref _disposed, 1);

            stopEvent = _stopEvent;
            showEvent = _showWindowEvent;
            listenerThread = _listenerThread;
            mutex = _mutex;
            ownsMutex = _ownsMutex;
            _stopEvent = null;
            _showWindowEvent = null;
            _listenerThread = null;
            _mutex = null;
            _ownsMutex = false;

            stopEvent?.Set();
        }

        bool threadExited = true;
        if (listenerThread is not null && listenerThread != Thread.CurrentThread)
        {
            threadExited = listenerThread.Join(1000);
        }

        bool shouldDisposeHandles = false;
        if (threadExited)
        {
            lock (_syncLock)
            {
                if (!_handlesDisposed)
                {
                    _handlesDisposed = true;
                    shouldDisposeHandles = true;
                }
            }
        }

        if (shouldDisposeHandles)
        {
            stopEvent?.Dispose();
            showEvent?.Dispose();
        }

        if (ownsMutex && mutex is not null)
        {
            try
            {
                mutex.ReleaseMutex();
            }
            catch (ApplicationException)
            {
            }
            catch (ObjectDisposedException)
            {
            }
        }

        mutex?.Dispose();
    }
}
