using System.Globalization;
namespace InstrumentPortal.Shared;
public static class TechnicalNumber {
 public static decimal Parse(string value,bool allowComma=false) {
  var culture=allowComma && value.Contains(',')?CultureInfo.GetCultureInfo("pt-BR"):CultureInfo.InvariantCulture;
  return decimal.Parse(value,NumberStyles.AllowLeadingSign|NumberStyles.AllowDecimalPoint|NumberStyles.AllowLeadingWhite|NumberStyles.AllowTrailingWhite,culture);
 }
}
