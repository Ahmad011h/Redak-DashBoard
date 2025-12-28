using DashBoard.Converters;
using Newtonsoft.Json;
//using Newtonsoft.Json.Converters;   // <-- add this
using System;
using System.ComponentModel.DataAnnotations;

namespace DashBoard.Models
{
    public class SIGNUP
    {
        public string Id { get; set; }

        [JsonProperty("AcceptedTermsAndConditions")]
        public bool AcceptedTermsAndConditions { get; set; }

        [JsonProperty("Email")]
        [Required, EmailAddress]
        public string Email { get; set; }

        [JsonIgnore] // do NOT store password in RTDB
        [Required, StringLength(100, MinimumLength = 8)]
        public string Password { get; set; }

        [JsonProperty("PhoneNumber")]
        public string PhoneNumber { get; set; }

        [JsonProperty("TypeAccount")] public string TypeAccount { get; set; }
        [JsonProperty("TypeUser")] public string TypeUser { get; set; }
        [JsonProperty("AgentCode")] public string AgentCode { get; set; }

        // --- Names ---
        [JsonProperty("FirstName")] public string FirstName { get; set; }

        // NEW
        [JsonProperty("SecondName")] public string SecondName { get; set; }

        // LEGACY (kept for older rows; optional to keep)

        [JsonProperty("LastName")] public string LastName { get; set; }

        [JsonProperty("Country")] public string Country { get; set; }
        [JsonProperty("City")] public string City { get; set; }
        [JsonProperty("Region")] public string Region { get; set; }

        // NEW: save actual date in ISO 8601 (e.g. 2025-09-16T12:34:56Z)
        [JsonProperty("DateOfRegistration")]
        [JsonConverter(typeof(FlexibleDateConverter))]   // <- use OUR converter
        public DateTime? DateOfRegistration { get; set; }

        // LEGACY timestamp (kept only for backward compatibility)

    }
}
