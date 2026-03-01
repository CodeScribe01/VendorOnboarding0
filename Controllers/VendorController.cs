using Microsoft.AspNetCore.Mvc;
using System.Numerics;
using VendorOnboardingSystem.Data;
using VendorOnboardingSystem.Models;
using VendorOnboardingSystem.ViewModels;

namespace VendorOnboardingSystem.Controllers
{
    public class VendorController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly IWebHostEnvironment _env;

        public VendorController(ApplicationDbContext context, IWebHostEnvironment env)
        {
            _context = context;
            _env = env;
        }

        // GET
        public IActionResult Register()
        {
            return View();
        }

        // POST
        [HttpPost]
        public async Task<IActionResult> Register(VendorRegistrationVM model)
        {
            var token = TempData["RegistrationToken"]?.ToString();

            if (!string.IsNullOrEmpty(token))
            {
                var invitation = _context.RegistrationInvitations
                    .FirstOrDefault(x => x.Token == token && !x.IsUsed && x.ExpiryDate > DateTime.Now);

                if (invitation == null)
                {
                    ModelState.AddModelError("", "Invalid or expired registration link.");
                    return View(model);
                }
            }

            if (!ModelState.IsValid)
                return View(model);

            // Check for existing GSTIN (if provided)
            if (!string.IsNullOrEmpty(model.GSTIN))
            {
                var existingGst = _context.Vendors
                    .FirstOrDefault(x => x.GSTIN == model.GSTIN);

                if (existingGst != null)
                {
                    ModelState.AddModelError("GSTIN", "GSTIN already registered.");
                    return View(model);
                }
            }

            // Check for existing PAN
            var existingPan = _context.Vendors
                .FirstOrDefault(x => x.PAN == model.PAN);

            if (existingPan != null)
            {
                ModelState.AddModelError("PAN", "PAN already registered.");
                return View(model);
            }

            // Check for existing Email (new validation)
            var existingEmail = _context.Vendors
                .FirstOrDefault(x => x.Email == model.Email);

            if (existingEmail != null)
            {
                ModelState.AddModelError("Email", "Email already registered.");
                return View(model);
            }

            // Create new vendor
            var vendor = new Vendor
            {
                Email = model.Email,  // Now coming from form, not invitation
                LegalName = model.LegalName,
                PAN = model.PAN,
                GSTIN = model.GSTIN,
                VendorType = model.VendorType,
                Status = "Pending",
                ReferenceNumber = GenerateReferenceNumber()
            };

            _context.Vendors.Add(vendor);
            await _context.SaveChangesAsync();

            // Save Bank Details
            var bank = new VendorBank
            {
                VendorId = vendor.VendorId,
                AccountNumber = model.AccountNumber,
                IFSC = model.IFSC,
                BankName = model.BankName
            };

            _context.VendorBanks.Add(bank);
            await _context.SaveChangesAsync();

            // Upload Documents
            await SaveDocument(model.PanFile, vendor.VendorId, "PAN");
            if (model.GstFile != null)
            {
                await SaveDocument(model.GstFile, vendor.VendorId, "GST");
            }

            // Update invitation if it exists
            if (!string.IsNullOrEmpty(token))
            {
                var invitation = _context.RegistrationInvitations
                    .FirstOrDefault(x => x.Token == token);
                if (invitation != null)
                {
                    invitation.Status = "Completed";
                    invitation.IsUsed = true;
                    await _context.SaveChangesAsync();
                }
            }

            ViewBag.ReferenceNumber = vendor.ReferenceNumber;
            return View("Success");
        }

        private string GenerateReferenceNumber()
        {
            return "VR-" + DateTime.Now.Ticks.ToString().Substring(10);
        }

        private async Task SaveDocument(IFormFile file, int vendorId, string docType)
        {
            if (file == null) return;

            var folderPath = Path.Combine(_env.WebRootPath, "uploads", "vendors", vendorId.ToString());

            if (!Directory.Exists(folderPath))
                Directory.CreateDirectory(folderPath);

            var filePath = Path.Combine(folderPath, file.FileName);

            using (var stream = new FileStream(filePath, FileMode.Create))
            {
                await file.CopyToAsync(stream);
            }

            var doc = new VendorDocument
            {
                VendorId = vendorId,
                DocumentType = docType,
                FilePath = filePath
            };

            _context.VendorDocuments.Add(doc);
            await _context.SaveChangesAsync();
        }

        public IActionResult RegisterWithToken(string token)
        {
            if (string.IsNullOrEmpty(token))
                return RedirectToAction("Register");

            var invitation = _context.RegistrationInvitations
                .FirstOrDefault(x => x.Token == token &&
                                    x.Status == "Pending" &&
                                    !x.IsUsed &&
                                    x.ExpiryDate > DateTime.Now);

            if (invitation == null)
            {
                ViewBag.Error = "Invalid or expired registration link. Please contact admin.";
                return View("InvalidToken");
            }

            // Store token in session or TempData to verify during registration
            TempData["RegistrationToken"] = token;

            // Return empty form - no pre-filled data
            var model = new VendorRegistrationVM();  

            // Optional: passing company name in ViewBag in case needed to show it somewhere
            ViewBag.InvitedCompany = invitation.CompanyName; // Just for reference, not pre-filled

            return View("Register", model);
        }


    }
}