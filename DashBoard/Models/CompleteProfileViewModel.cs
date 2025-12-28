using System.ComponentModel.DataAnnotations;

namespace DashBoard.Models
{
    public class CompleteProfileViewModel
    {
        [Required, StringLength(80)]
        public string FirstName { get; set; }

        [StringLength(80)]
        public string SecondName { get; set; }

        [Required, StringLength(80)]
        public string LastName { get; set; }

        [Required, StringLength(80)]
        public string Country { get; set; }

        [Required, StringLength(80)]
        public string City { get; set; }

        [StringLength(120)]
        public string Region { get; set; } // province/governorate/district

        // Optional: pre-fill from existing profile
        public string PhoneNumber { get; set; }
        public string Email { get; set; }
    }
}
