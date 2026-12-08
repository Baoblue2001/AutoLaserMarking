using System.Globalization;
using System.Windows.Forms;

namespace SLTtechSoft
{
    /// <summary>
    /// NumericUpDown that always displays and accepts a dot as decimal separator,
    /// independent of the Windows regional decimal separator.
    /// </summary>
    public class DotDecimalNumericUpDown : NumericUpDown
    {
        protected override void UpdateEditText()
        {
            base.UpdateEditText();

            string separator = CultureInfo.CurrentCulture.NumberFormat.NumberDecimalSeparator;
            if (!string.IsNullOrEmpty(separator) && separator != ".")
                Text = Text.Replace(separator, ".");
        }

        protected override void ValidateEditText()
        {
            string separator = CultureInfo.CurrentCulture.NumberFormat.NumberDecimalSeparator;
            if (!string.IsNullOrEmpty(separator) && separator != ".")
                Text = Text.Replace(".", separator);

            base.ValidateEditText();
        }
    }
}
