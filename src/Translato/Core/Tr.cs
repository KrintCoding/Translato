using Microsoft.UI.Xaml.Markup;

namespace Translato.Core;

[MarkupExtensionReturnType(ReturnType = typeof(string))]
public sealed partial class Tr : MarkupExtension
{
    public string K { get; set; } = "";

    protected override object ProvideValue() => Loc.T(K);
}
