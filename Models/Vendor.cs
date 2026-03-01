using System.ComponentModel.DataAnnotations;

namespace VendorOnboardingSystem.Models
{
    public class Vendor
    {
        [Key]
        public int VendorId { get; set; }

        [Required]
        [EmailAddress]
        public string Email { get; set; }  // Add this field if missing

        [Required]
        public string LegalName { get; set; }

        [Required]
        public string PAN { get; set; }

        public string GSTIN { get; set; }

        public string VendorType { get; set; }

        public string Status { get; set; }

        public string ReferenceNumber { get; set; }

        public string? VendorCode { get; set; }

        public string? RejectionReason { get; set; }

        public bool IsLocked { get; set; }
    }
}