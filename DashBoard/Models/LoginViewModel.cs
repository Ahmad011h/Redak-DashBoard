using System.ComponentModel.DataAnnotations;

namespace DashBoard.Models
{
    public class LoginViewModel
    {
        [Required]
        [Display(Name = "Email or phone")]
        // Accept either: +######## (8–15 digits)  OR  a simple email pattern
        [RegularExpression(@"(^\+\d{8,15}$)|(^[^@\s]+@[^@\s]+\.[^@\s]+$)",
            ErrorMessage = "Enter a valid email or an E.164 phone (e.g. +9665xxxxxxx).")]
        public string Email { get; set; }   // holds email OR phone

        [Required]
        [MinLength(8, ErrorMessage = "Password must be at least 8 characters.")]
        [DataType(DataType.Password)]
        public string Password { get; set; }
    }
}
