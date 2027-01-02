using System.Globalization;
using System.Text;
using System.Windows.Automation;
using System.Windows.Automation.Provider;
#pragma warning disable CS8765 // AccessibleObject setters accept null to reset a value; overrides keep the same contract.

namespace Audriva;

/// <summary>
/// UI Automation provider and legacy MSAA accessible object for
/// <see cref="FlatVolumeSlider"/>. The control is owner-drawn, so WinForms has
/// no built-in slider pattern for it. This partial exposes the slider role,
/// 0-100 value, disabled state and muted status through UI Automation
/// (RangeValue + Value patterns) and keeps the MSAA value in sync for older
/// screen readers.
/// </summary>
internal sealed partial class FlatVolumeSlider : IRawElementProviderSimple, IRangeValueProvider, IValueProvider
{
    private const int WmGetObject = 0x003D;
    private const string SliderAutomationId = "InputGainSlider";

    private IRawElementProviderSimple? _hostProvider;

    protected override AccessibleObject CreateAccessibilityInstance() =>
        new FlatVolumeSliderAccessibleObject(this);

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        _hostProvider = null;
    }

    protected override void OnHandleDestroyed(EventArgs e)
    {
        _hostProvider = null;
        base.OnHandleDestroyed(e);
    }

    protected override void WndProc(ref Message m)
    {
        // UI Automation asks the window for its provider with UiaRootObjectId.
        // Answering here gives Narrator and other UIA clients the real slider
        // patterns instead of a generic pane.
        if (m.Msg == WmGetObject && m.LParam == new IntPtr(AutomationInteropProvider.RootObjectId))
        {
            m.Result = AutomationInteropProvider.ReturnRawElementProvider(Handle, m.WParam, m.LParam, this);
            return;
        }

        base.WndProc(ref m);
    }

    ProviderOptions IRawElementProviderSimple.ProviderOptions =>
        ProviderOptions.ServerSideProvider | ProviderOptions.UseComThreading;

    IRawElementProviderSimple IRawElementProviderSimple.HostRawElementProvider
    {
        get
        {
            if (_hostProvider is null)
                _hostProvider = AutomationInteropProvider.HostProviderFromHandle(Handle);
            return _hostProvider;
        }
    }

    object? IRawElementProviderSimple.GetPatternProvider(int patternId)
    {
        if (patternId == RangeValuePatternIdentifiers.Pattern.Id ||
            patternId == ValuePatternIdentifiers.Pattern.Id)
        {
            return this;
        }

        return null;
    }

    object? IRawElementProviderSimple.GetPropertyValue(int propertyId)
    {
        if (propertyId == AutomationElementIdentifiers.NameProperty.Id) return ResolveAccessibleName();
        if (propertyId == AutomationElementIdentifiers.ControlTypeProperty.Id) return ControlType.Slider.Id;
        if (propertyId == AutomationElementIdentifiers.IsEnabledProperty.Id) return Enabled;
        if (propertyId == AutomationElementIdentifiers.IsKeyboardFocusableProperty.Id) return true;
        if (propertyId == AutomationElementIdentifiers.HasKeyboardFocusProperty.Id) return Focused;
        if (propertyId == AutomationElementIdentifiers.AutomationIdProperty.Id) return SliderAutomationId;
        if (propertyId == AutomationElementIdentifiers.HelpTextProperty.Id) return BuildUiaHelpText();
        if (propertyId == AutomationElementIdentifiers.ItemStatusProperty.Id) return CurrentItemStatus;
        if (propertyId == AutomationElementIdentifiers.IsControlElementProperty.Id) return true;
        if (propertyId == AutomationElementIdentifiers.IsContentElementProperty.Id) return true;
        if (propertyId == AutomationElementIdentifiers.IsOffscreenProperty.Id) return !IsHandleCreated || !Visible;
        if (propertyId == AutomationElementIdentifiers.ClassNameProperty.Id) return nameof(FlatVolumeSlider);
        if (propertyId == AutomationElementIdentifiers.FrameworkIdProperty.Id) return "WinForms";
        if (propertyId == AutomationElementIdentifiers.IsRangeValuePatternAvailableProperty.Id) return true;
        if (propertyId == AutomationElementIdentifiers.IsValuePatternAvailableProperty.Id) return true;
        if (propertyId == RangeValuePatternIdentifiers.ValueProperty.Id) return (double)_value;
        if (propertyId == RangeValuePatternIdentifiers.IsReadOnlyProperty.Id) return !Enabled;
        if (propertyId == RangeValuePatternIdentifiers.MinimumProperty.Id) return (double)_minimum;
        if (propertyId == RangeValuePatternIdentifiers.MaximumProperty.Id) return (double)_maximum;
        if (propertyId == RangeValuePatternIdentifiers.LargeChangeProperty.Id) return (double)_largeChange;
        if (propertyId == RangeValuePatternIdentifiers.SmallChangeProperty.Id) return (double)_smallChange;
        if (propertyId == ValuePatternIdentifiers.ValueProperty.Id) return FormatValueText();
        if (propertyId == ValuePatternIdentifiers.IsReadOnlyProperty.Id) return !Enabled;
        return null;
    }

    double IRangeValueProvider.Value => _value;
    double IRangeValueProvider.Minimum => _minimum;
    double IRangeValueProvider.Maximum => _maximum;
    double IRangeValueProvider.SmallChange => _smallChange;
    double IRangeValueProvider.LargeChange => _largeChange;
    bool IRangeValueProvider.IsReadOnly => !Enabled;

    void IRangeValueProvider.SetValue(double value)
    {
        if (!Enabled)
            throw new ElementNotEnabledException();
        if (double.IsNaN(value) || double.IsInfinity(value) || value < _minimum || value > _maximum)
            throw new ArgumentOutOfRangeException(nameof(value));

        SetValueFromAutomation((int)Math.Round(value, MidpointRounding.AwayFromZero));
    }

    string IValueProvider.Value => FormatValueText();
    bool IValueProvider.IsReadOnly => !Enabled;

    void IValueProvider.SetValue(string value)
    {
        if (!Enabled)
            throw new ElementNotEnabledException();
        ArgumentNullException.ThrowIfNull(value);

        if (!TryParseValueText(value, out var percent))
            throw new ArgumentException("Enter an Input gain percentage from 0 to 100.", nameof(value));
        if (percent < _minimum || percent > _maximum)
            throw new ArgumentOutOfRangeException(nameof(value));

        SetValueFromAutomation(percent);
    }

    internal static bool TryParseValueText(string? value, out int percent)
    {
        percent = 0;
        if (string.IsNullOrWhiteSpace(value))
            return false;

        var text = value.Trim();
        // Accept the string this provider returns for a muted stream.
        const string mutedSuffix = "(muted)";
        if (text.EndsWith(mutedSuffix, StringComparison.OrdinalIgnoreCase))
            text = text[..^mutedSuffix.Length].TrimEnd();
        if (text.EndsWith('%'))
            text = text[..^1].TrimEnd();

        return int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out percent);
    }

    private void SetValueFromAutomation(int percent)
    {
        if (InvokeRequired)
        {
            try
            {
                BeginInvoke(new Action(() => Value = percent));
            }
            catch (InvalidOperationException)
            {
                // The window is closing or has already been disposed.
            }
            return;
        }

        Value = percent;
    }

    private string CurrentItemStatus => _muted ? "Muted" : string.Empty;

    private string ResolveAccessibleName() =>
        string.IsNullOrWhiteSpace(AccessibleName) ? InputGainAccessibleName : AccessibleName!;

    private string FormatValueText() => FormatValueText(_value, _muted);

    private static string FormatValueText(int value, bool muted)
    {
        var text = value.ToString(CultureInfo.InvariantCulture) + "%";
        return muted ? text + " (muted)" : text;
    }

    private string BuildUiaHelpText() => BuildUiaHelpText(Enabled, _muted);

    private string BuildUiaHelpText(bool enabled, bool muted)
    {
        var description = AccessibleDescription;
        if (string.IsNullOrWhiteSpace(description))
            description = InputGainAccessibleDescription;

        var builder = new StringBuilder(description!.Trim());
        if (muted)
            builder.Append(" Muted.");
        if (!enabled)
            builder.Append(" Unavailable until Windows lists an audio stream for the phone.");
        return builder.ToString();
    }

    private void OnValueChanged(int oldValue)
    {
        if (!IsHandleCreated || IsDisposed)
            return;

        AccessibilityNotifyClients(AccessibleEvents.ValueChange, -1);
        RaisePropertyChanged(
            RangeValuePatternIdentifiers.ValueProperty,
            (double)oldValue,
            (double)_value);
        RaisePropertyChanged(
            ValuePatternIdentifiers.ValueProperty,
            FormatValueText(oldValue, _muted),
            FormatValueText());
    }

    private void OnMutedChanged(bool oldMuted)
    {
        if (!IsHandleCreated || IsDisposed)
            return;

        AccessibilityNotifyClients(AccessibleEvents.DescriptionChange, -1);
        RaisePropertyChanged(
            AutomationElementIdentifiers.ItemStatusProperty,
            oldMuted ? "Muted" : string.Empty,
            CurrentItemStatus);
        RaisePropertyChanged(
            ValuePatternIdentifiers.ValueProperty,
            FormatValueText(_value, oldMuted),
            FormatValueText());
        RaisePropertyChanged(
            AutomationElementIdentifiers.HelpTextProperty,
            BuildUiaHelpText(Enabled, oldMuted),
            BuildUiaHelpText());
    }

    private void OnEnabledChangedForAccessibility()
    {
        if (!IsHandleCreated || IsDisposed)
            return;

        var nowEnabled = Enabled;
        AccessibilityNotifyClients(AccessibleEvents.StateChange, -1);
        RaisePropertyChanged(
            AutomationElementIdentifiers.IsEnabledProperty,
            !nowEnabled,
            nowEnabled);
        RaisePropertyChanged(
            RangeValuePatternIdentifiers.IsReadOnlyProperty,
            nowEnabled,
            !nowEnabled);
        RaisePropertyChanged(
            ValuePatternIdentifiers.IsReadOnlyProperty,
            nowEnabled,
            !nowEnabled);
        RaisePropertyChanged(
            AutomationElementIdentifiers.HelpTextProperty,
            BuildUiaHelpText(!nowEnabled, _muted),
            BuildUiaHelpText(nowEnabled, _muted));
    }

    private void OnFocusChangedForAccessibility()
    {
        if (Focused)
            RaiseAutomationEvent(AutomationElementIdentifiers.AutomationFocusChangedEvent);
    }

    private void RaisePropertyChanged(AutomationProperty property, object oldValue, object newValue)
    {
        if (!IsHandleCreated || IsDisposed || !AutomationInteropProvider.ClientsAreListening)
            return;

        try
        {
            AutomationInteropProvider.RaiseAutomationPropertyChangedEvent(
                this,
                new AutomationPropertyChangedEventArgs(property, oldValue, newValue));
        }
        catch (Exception)
        {
            // Accessibility notifications are best-effort and must never affect audio control.
        }
    }

    private void RaiseAutomationEvent(AutomationEvent automationEvent)
    {
        if (!IsHandleCreated || IsDisposed || !AutomationInteropProvider.ClientsAreListening)
            return;

        try
        {
            AutomationInteropProvider.RaiseAutomationEvent(
                automationEvent,
                this,
                new AutomationEventArgs(automationEvent));
        }
        catch (Exception)
        {
            // Accessibility notifications are best-effort and must never affect audio control.
        }
    }

    private sealed class FlatVolumeSliderAccessibleObject : ControlAccessibleObject
    {
        private readonly FlatVolumeSlider _owner;

        public FlatVolumeSliderAccessibleObject(FlatVolumeSlider owner) : base(owner)
        {
            _owner = owner;
        }

        public override AccessibleRole Role => AccessibleRole.Slider;

        public override string Name
        {
            get => _owner.ResolveAccessibleName();
            set => base.Name = value;
        }

        public override string Description => _owner.BuildUiaHelpText();

        public override string Value
        {
            get => _owner.Value.ToString(CultureInfo.InvariantCulture);
            set
            {
                if (!_owner.Enabled)
                    return;
                if (int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var percent))
                    _owner.Value = percent;
            }
        }

        public override AccessibleStates State
        {
            get
            {
                var state = base.State | AccessibleStates.Focusable;
                if (!_owner.Enabled)
                    state |= AccessibleStates.Unavailable;
                return state;
            }
        }
    }
}
