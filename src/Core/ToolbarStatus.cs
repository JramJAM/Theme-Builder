// SPDX-FileCopyrightText: 2026 JramJAM
// SPDX-License-Identifier: LicenseRef-MIT-Plus-Commons-Clause-1.0
using System;
using System.Threading;
using System.Threading.Tasks;

namespace JAMThemeBuilder;

internal enum StatusKind { Idle, Unsaved, Busy, Success, Neutral, Warning, Error }
internal enum StatusAction { Other, Open, Save, Import, Export, Appearance }
internal readonly record struct StatusMessage(StatusKind Kind, string Text);

// The UI supplies current editor and file state. Timed feedback never replaces
// that state, so a warning or an outstanding edit can outlive a transfer.
internal sealed class ToolbarStatus : IDisposable
{
    private bool dirty;
    private string? validation, warning, error, operation;
    private StatusMessage? result;
    private StatusAction failedAction;
    private CancellationTokenSource? expiry;
    internal event Action? Changed;
    internal StatusMessage Current { get; private set; } = new(StatusKind.Idle, "");
    internal bool CanDismiss => Current.Kind == StatusKind.Error;

    internal void Update(bool dirty, string? validation, string? warning)
    {
        if (dirty && !this.dirty && operation == null) ClearResult();
        this.dirty = dirty;
        this.validation = validation;
        this.warning = warning;
        Refresh();
    }

    internal void Working(string text)
    {
        ClearResult();
        operation = text;
        Refresh();
    }

    internal void EndWork()
    {
        operation = null;
        Refresh();
    }

    internal void Error(string message) => Error(message, StatusAction.Other);

    internal void Error(string message, StatusAction action)
    {
        ClearResult();
        failedAction = action;
        error = message;
        Refresh();
    }

    internal void Dismiss()
    {
        error = null;
        Refresh();
    }

    internal void Reset()
    {
        ClearResult();
        Dismiss();
    }

    internal void Saved() => ShowResult(StatusKind.Success, "Saved", 3, StatusAction.Save);
    internal void Completed(string summary, StatusAction action = StatusAction.Export) =>
        ShowResult(StatusKind.Success, summary, 5, action);
    internal void Cancelled() => ShowResult(StatusKind.Neutral, "Cancelled", 3);

    private void ShowResult(StatusKind kind, string message, int seconds, StatusAction action = StatusAction.Other)
    {
        ClearResult();
        // Exporting a copy does not resolve a failure to save the working file.
        if (kind == StatusKind.Success && failedAction == action) error = null;
        result = new(kind, message);
        expiry = new CancellationTokenSource();
        _ = ExpireAsync(expiry.Token, seconds);
        Refresh();
    }

    private async Task ExpireAsync(CancellationToken token, int seconds)
    {
        try { await Task.Delay(TimeSpan.FromSeconds(seconds), token); }
        catch (OperationCanceledException) { return; }
        // A newer operation may have started while this continuation was queued.
        if (token.IsCancellationRequested) return;
        ClearResult();
        Refresh();
    }

    private void ClearResult()
    {
        expiry?.Cancel();
        expiry?.Dispose();
        expiry = null;
        result = null;
    }

    private void Refresh()
    {
        StatusMessage next = operation != null ? new(StatusKind.Busy, operation)
            : error != null ? new(StatusKind.Error, error)
            : (validation ?? warning) is string issue ? new(StatusKind.Warning, issue)
            : result ?? (dirty ? new(StatusKind.Unsaved, "Unsaved changes") : new(StatusKind.Idle, ""));
        if (Current == next) return;
        Current = next;
        Changed?.Invoke();
    }

    public void Dispose()
    {
        Changed = null;
        ClearResult();
    }
}
