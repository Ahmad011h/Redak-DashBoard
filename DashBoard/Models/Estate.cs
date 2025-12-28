using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations.Schema;
using DashBoard.Converters;
using Newtonsoft.Json;

namespace DashBoard.Models
{
    public class Fasilty { public string ID { get; set; } public string Name { get; set; } public string NameEn { get; set; } public string Price { get; set; } }

    public class RoomInfo { public string ID { get; set; } public string Name { get; set; } public string BioAr { get; set; } public string BioEn { get; set; } public string Price { get; set; } }
    public partial class Estate
    {

        //public partial class Estate
        //{
        // ------- Hotel-only extras -------
        [Newtonsoft.Json.JsonProperty("Fasilty")]   // optional (name already matches)
        public Dictionary<string, Fasilty> Fasilty { get; set; } = new Dictionary<string, Fasilty>();
        //public Dictionary<string, RoomInfo> Rooms { get; set; }
        public string Price { get; set; }       // starting / nightly
            public string PriceLast { get; set; }   // discounted

            // keep toggles as strings ("1"/"0" like the rest of your model)
            public string HasBarber { get; set; }
            public string HasGym { get; set; }
            public string HasMassage { get; set; }
            public string HasSwimmingPool { get; set; }
            public string HasJacuzziInRoom { get; set; }

            // Optional free-form facilities/tags
            public List<string> Facility { get; set; }

            // Rooms by category (Business, Double, Family, GrandSuite, Single, Suite)
            public Dictionary<string, RoomInfo> Rooms { get; set; }
        //}
        // convenience (not stored)
        [NotMapped] public string EstateID { get; set; }   // key under its category (e.g. "277")
        [NotMapped] public string Category { get; set; }   // Restaurant/Coffee/hottle (for listing)

        // stored (strings for almost everything per your schema)
        public string IDEstate { get; set; }
        public string IDUser { get; set; }

        public string NameAr { get; set; }
        public string NameEn { get; set; }
        [JsonProperty("Owner of Estate Name")] public string OwnerName { get; set; }

        public string BranchAr { get; set; }
        public string BranchEn { get; set; }

        public string BioAr { get; set; }
        public string BioEn { get; set; }

        public string Country { get; set; }
        public string City { get; set; }
        public string State { get; set; }

        public string Entry { get; set; }
        public string Sessions { get; set; }

        public string EstatePhoneNumber { get; set; }
        public string MenuLink { get; set; }
        public string FacilityPdfUrl { get; set; }
        public string TaxPdfUrl { get; set; }

        // Lat/Lon explicitly as double? (your requirement)
        public double? Lat { get; set; }
        public double? Lon { get; set; }

        // toggles & prices as strings ("0"/"1" for toggles, numbers as strings)
        public string IsThereBreakfastLounge { get; set; }
        public string BreakfastLoungePrice { get; set; }
        public string IsThereLaunchLounge { get; set; }
        public string LaunchLoungePrice { get; set; }
        public string IsThereDinnerLounge { get; set; }
        public string DinnerLoungePrice { get; set; }

        public string HasKidsArea { get; set; }
        public string HasValet { get; set; }
        public string ValetWithFees { get; set; }
        public string IsSmokingAllowed { get; set; }
        public string Music { get; set; }

        public string Type { get; set; }                 // "1"=hottle, "2"=Coffee, "3"=Restaurant
        public string TypeofRestaurant { get; set; }     // when Type=="3"

        public string additionals { get; set; }
        public string roomServices { get; set; }

        [JsonConverter(typeof(FlexibleDateConverter))]
        public DateTime? DateOfRegisteredEstate { get; set; }

        // "1"=Under process, "2"=Accepted, "3"=Rejected
        public string IsAccepted { get; set; }
        public string IsCompleted { get; set; }          // "0" / "1"

        public List<string> ImageUrls { get; set; }

        // optional storage helpers
        public string StorageImagesPrefix { get; set; }           // gs://bucket/<EstateID>
        public string FacilityPdfStoragePath { get; set; }        // gs://bucket/estates/<EstateID>/facility_document.pdf
        public string TaxPdfStoragePath { get; set; }             // gs://bucket/estates/<EstateID>/tax_document.pdf
    }
}