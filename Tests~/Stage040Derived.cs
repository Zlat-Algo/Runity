// Наследник пользовательского компонента для проверки динамических привязок.
public sealed class Stage040Derived : Stage040Fixture
{
    public override void LegacyOverride() => вызовы++;
    public new void LegacyHidden() => вызовы++;
    public void LegacyOverload(string value) => вызовы += value.Length;
}
