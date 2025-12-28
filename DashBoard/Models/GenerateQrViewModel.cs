using System.Collections.Generic;

namespace DashBoard.Models
{
    public class GenerateQrViewModel
    {
        public GenerateQrViewModel()
        {
            Estates = new List<GenerateQrEstateItem>();
        }

        // left list
        public List<GenerateQrEstateItem> Estates { get; set; }

        // which estate is currently opened
        public string SelectedEstateId { get; set; }
        public string SelectedEstateLabel { get; set; }
        public string SelectedEstateType { get; set; }   // "1" = hotel, "2" = coffee, "3" = restaurant

        // QR image (data:image/png;base64,....)
        public string QrImageUrl { get; set; }

        // the URL / payload we encoded inside the QR (just to show it)
        public string CheckInUrl { get; set; }

        // formatted “valid until …”
        public string ExpiresAtText { get; set; }

        // 3 for restaurant/coffee, 24 for hotel
        public int DurationHours { get; set; }

        // small helper for the view
        public bool HasQr
        {
            get { return !string.IsNullOrWhiteSpace(QrImageUrl); }
        }
    }

    public class GenerateQrEstateItem
    {
        public string Id { get; set; }      // "301"
        public string Label { get; set; }   // "Restaurant #301 - hh"
        public string Type { get; set; }    // "1" hotel, "2" coffee, "3" restaurant
    }
}