namespace Asv.Avalonia;

public static class PropertyEditorRegistrations
{
    extension(ControlsRegistrations.Builder builder)
    {
        public ControlsRegistrations.Builder RegisterPropertyEditor()
        {
            builder
                .AppBuilder.ViewLocator.RegisterViewFor<
                    PropertyEditorViewModel,
                    PropertyEditorView
                >()
                .RegisterViewFor<ExtendedPropertyEditorViewModel, ExtendedPropertyEditorView>()
                .RegisterViewFor<PropertyTextBoxViewModel, PropertyTextBoxView>()
                /*
                .RegisterViewFor<IDatePickerEditor, PropertyDatePickerView>()
                */
                .RegisterViewFor<PropertyComboBoxViewModel, PropertyComboBoxView>()
                .RegisterViewFor<
                    PropertyToggleButtonGroupViewModel,
                    PropertyToggleButtonGroupView
                >()
                .RegisterViewFor<PropertyUnitViewModel, PropertyUnitView>()
                .RegisterViewFor<
                    PropertyUnitWithLooseValueViewModel,
                    PropertyUnitWithLooseValueView
                >()
                .RegisterViewFor<PropertySliderViewModel, PropertySliderView>()
                .RegisterViewFor<PropertyToggleSwitchViewModel, PropertyToggleSwitchView>()
                .RegisterViewFor<PropertyButtonViewModel, PropertyButtonView>();

            return builder;
        }
    }
}
