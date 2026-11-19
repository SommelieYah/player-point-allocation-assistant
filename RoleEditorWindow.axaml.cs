using System;
using Avalonia.Controls;
using eFootballProgressionPlanner.ViewModels;

namespace eFootballProgressionPlanner;

public partial class RoleEditorWindow : Window
{
    bool _forceClose;

    public RoleEditorWindow()
    {
        InitializeComponent();
    }

    public RoleEditorWindow(RoleEditorViewModel vm) : this()
    {
        DataContext = vm;
        vm.CloseRequested += (_, _) =>
        {
            _forceClose = true;
            Close();
        };
        Closing += (_, e) =>
        {
            if (_forceClose) return;
            if (!vm.TryClose()) e.Cancel = true;
        };
        Closed += (_, _) => vm.Dispose();
    }
}
