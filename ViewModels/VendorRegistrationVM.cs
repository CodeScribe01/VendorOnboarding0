using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Http;

namespace VendorOnboardingSystem.ViewModels
{
    public class VendorRegistrationVM
    {
        [Required(ErrorMessage = "Email is required")]
        [EmailAddress(ErrorMessage = "Invalid email format")]
        [Display(Name = "Email Address")]
        public string Email { get; set; }

        [Required(ErrorMessage = "Legal Name is required")]
        [Display(Name = "Legal Name")]
        public string LegalName { get; set; }

        [Required(ErrorMessage = "PAN is required")]
        [Display(Name = "PAN")]
        public string PAN { get; set; }

        [Display(Name = "GSTIN (Optional)")]
        public string? GSTIN { get; set; }

        [Required(ErrorMessage = "Vendor Type is required")]
        [Display(Name = "Vendor Type")]
        public string VendorType { get; set; }

        [Required(ErrorMessage = "Account Number is required")]
        [Display(Name = "Account Number")]
        public string AccountNumber { get; set; }

        [Required(ErrorMessage = "IFSC Code is required")]
        [Display(Name = "IFSC Code")]
        public string IFSC { get; set; }

        [Required(ErrorMessage = "Bank Name is required")]
        [Display(Name = "Bank Name")]
        public string BankName { get; set; }

        [Required(ErrorMessage = "PAN Card copy is required")]
        [Display(Name = "PAN Card Copy")]
        public IFormFile PanFile { get; set; }

        [Display(Name = "GST Certificate")]
        public IFormFile? GstFile { get; set; }
    }
}