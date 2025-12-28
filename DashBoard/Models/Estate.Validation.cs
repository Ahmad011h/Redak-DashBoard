using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Globalization;
using System.Linq;

namespace DashBoard.Models
{
    // Estate must be partial to split across files
    public partial class Estate : IValidatableObject
    {
        private static bool NonEmpty(string s) => !string.IsNullOrWhiteSpace(s);
        private static bool PriceHasValue(string s)
        {
            if (string.IsNullOrWhiteSpace(s)) return false;
            // accept 12 or "12.50" or "12,50"
            s = s.Trim().Replace(',', '.');
            return decimal.TryParse(s, NumberStyles.Number, CultureInfo.InvariantCulture, out var d) && d > 0;
        }

        private static bool RoomHasAnything(RoomInfo r)
        {
            if (r == null) return false;
            // consider room filled if has a name OR a positive price OR any bio text
            return NonEmpty(r.Name) || PriceHasValue(r.Price) || NonEmpty(r.BioAr) || NonEmpty(r.BioEn);
        }

        public IEnumerable<ValidationResult> Validate(ValidationContext ctx)
        {
            // Only for Hotel (your Type "1")
            if (!string.Equals(this.Type, "1", StringComparison.Ordinal))
                return Enumerable.Empty<ValidationResult>();

            var rooms = this.Rooms ?? new Dictionary<string, RoomInfo>();

            // keys you use in the views
            var keys = new[] { "Business", "Double", "Family", "GrandSuite", "Single", "Suite" };

            bool any = keys.Any(k => rooms.TryGetValue(k, out var r) && RoomHasAnything(r));

            if (!any)
            {
                // model-level error (it will show in @Html.ValidationSummary / validation summary)
                return new[]
                {
                    new ValidationResult(
                        "For hotels, please fill at least one room (Business, Double, Family, Grand Suite, Single, or Suite).",
                        new[] { "Rooms" })
                };
            }

            return Enumerable.Empty<ValidationResult>();
        }
    }
}