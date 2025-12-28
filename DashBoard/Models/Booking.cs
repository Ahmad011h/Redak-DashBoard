using System;

namespace DashBoard.Models
{
    // Shape of items under App/Booking/Book/<IDBook>
    public class Booking
    {
        public string IDBook { get; set; }       // RTDB key (string)
        public string IDEstate { get; set; }
        public string IDOwner { get; set; }      // provider id (TypeUser=2)
        public string IDUser { get; set; }

        public string Type { get; set; }         // "3"=Restaurant, "2"=Coffee, "1"=Hotel
        public string Status { get; set; }       // "0" Under process, "1" Accepted, "2" Rejected

        public string NameEn { get; set; }       // estate name (en)
        public string NameAr { get; set; }       // (not used in this page)

        public string NameUser { get; set; }
        public string PhoneNumber { get; set; }

        public string StartDate { get; set; }    // as stored by the app
        public string EndDate { get; set; }      // (unused for restaurant/coffee)
        public string Clock { get; set; }        // time-of-day if present

        public string Rating { get; set; }       // user's own rating value (string in RTDB)
        public string Smoker { get; set; }       // "1"/"0" or "true"/"false" per your app
        public string Allergies { get; set; }

        // Other fields exist in RTDB but not required here:
        public string City { get; set; }
        public string State { get; set; }
        public string Country { get; set; }
        public string DateOfBooking { get; set; }
    }
}