using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using VendorOnboardingSystem.Data;
using VendorOnboardingSystem.Models;
using VendorOnboardingSystem.ViewModels;
using System.Security.Cryptography;
using System.Net.Mail;
using System.Net;

namespace VendorOnboardingSystem.Controllers
{
    public class AdminController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly IConfiguration _configuration;

        public AdminController(ApplicationDbContext context, IConfiguration configuration)
        {
            _context = context;
            _configuration = configuration;
        }

        public IActionResult Login()
        {
            return View();
        }

        [HttpPost]
        public IActionResult Login(string username, string password)
        {
            var admin = _context.AdminUsers
                .FirstOrDefault(x => x.Username == username && x.Password == password);

            if (admin != null)
            {
                HttpContext.Session.SetString("AdminUser", admin.Username);
                return RedirectToAction("Dashboard");
            }

            ViewBag.Error = "Invalid credentials";
            return View();
        }

        public IActionResult Dashboard()
        {
            if (HttpContext.Session.GetString("AdminUser") == null)
                return RedirectToAction("Login");

            var pendingVendors = _context.Vendors
                .Where(x => x.Status == "Pending")
                .ToList();

            return View(pendingVendors);
        }

        public IActionResult Details(int id)
        {
            if (HttpContext.Session.GetString("AdminUser") == null)
                return RedirectToAction("Login");

            var vendor = _context.Vendors.FirstOrDefault(x => x.VendorId == id);
            var bank = _context.VendorBanks.FirstOrDefault(x => x.VendorId == id);
            var docs = _context.VendorDocuments.Where(x => x.VendorId == id).ToList();

            ViewBag.Bank = bank;
            ViewBag.Documents = docs;

            return View(vendor);
        }

        private string GenerateVendorCode()
        {
            var count = _context.Vendors.Count(x => x.Status == "Approved") + 1;
            return "VND" + count.ToString("D4");
        }

        [HttpPost]
        public IActionResult Approve(int id)
        {
            if (HttpContext.Session.GetString("AdminUser") == null)
                return RedirectToAction("Login");

            var vendor = _context.Vendors.FirstOrDefault(x => x.VendorId == id);

            if (vendor == null)
                return NotFound();

            if (vendor.Status == "Approved")
                return RedirectToAction("Dashboard");

            vendor.Status = "Approved";
            vendor.IsLocked = true;
            vendor.VendorCode = GenerateVendorCode();

            _context.SaveChanges();

            return RedirectToAction("Dashboard");
        }

        [HttpPost]
        public IActionResult Reject(int id, string reason)
        {
            if (HttpContext.Session.GetString("AdminUser") == null)
                return RedirectToAction("Login");

            var vendor = _context.Vendors.FirstOrDefault(x => x.VendorId == id);

            if (vendor == null)
                return NotFound();

            vendor.Status = "Rejected";
            vendor.RejectionReason = reason;
            vendor.IsLocked = false;

            _context.SaveChanges();

            return RedirectToAction("Dashboard");
        }

        public IActionResult Approved()
        {
            if (HttpContext.Session.GetString("AdminUser") == null)
                return RedirectToAction("Login");

            var approved = _context.Vendors
                .Where(x => x.Status == "Approved")
                .ToList();

            return View(approved);
        }

        public IActionResult Rejected()
        {
            if (HttpContext.Session.GetString("AdminUser") == null)
                return RedirectToAction("Login");

            var rejected = _context.Vendors
                .Where(x => x.Status == "Rejected")
                .ToList();

            return View(rejected);
        }

        public IActionResult Logout()
        {
            HttpContext.Session.Clear();
            return RedirectToAction("Login");
        }

        // New Invitation Methods
        public IActionResult InviteVendor()
        {
            if (HttpContext.Session.GetString("AdminUser") == null)
                return RedirectToAction("Login");

            return View();
        }

        [HttpPost]
        public async Task<IActionResult> InviteVendor(InvitationVM model)
        {
            if (HttpContext.Session.GetString("AdminUser") == null)
                return RedirectToAction("Login");

            if (!ModelState.IsValid)
                return View(model);

            try
            {
                // Check if email already has a pending invitation
                var existingInvitation = _context.RegistrationInvitations
                    .FirstOrDefault(x => x.Email == model.Email && x.Status == "Pending" && x.ExpiryDate > DateTime.Now);

                if (existingInvitation != null)
                {
                    ViewBag.Message = "An invitation has already been sent to this email.";
                    return View(model);
                }

                // Generate unique token
                var token = GenerateUniqueToken();

                var invitation = new RegistrationInvitation
                {
                    Email = model.Email,
                    Token = token,
                    CompanyName = model.CompanyName,
                    ExpiryDate = DateTime.Now.AddDays(7),
                    IsUsed = false,
                    CreatedAt = DateTime.Now,
                    Status = "Pending"
                };

                _context.RegistrationInvitations.Add(invitation);
                await _context.SaveChangesAsync();

                // Generate registration link
                var registrationLink = Url.Action("RegisterWithToken", "Vendor",
                    new { token = token }, protocol: HttpContext.Request.Scheme);

                // Send email
                await SendInvitationEmail(model.Email, registrationLink, model.CompanyName);

                ViewBag.Message = "Invitation sent successfully!";
                return View(model);
            }
            catch (Exception ex)
            {
                // Show the actual error
                ViewBag.Error = $"Error sending invitation: {ex.Message}";
                return View(model);
            }
        }

        private string GenerateUniqueToken()
        {
            const string chars = "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789";
            var random = new Random();
            string token;

            do
            {
                token = new string(Enumerable.Repeat(chars, 8)
                    .Select(s => s[random.Next(s.Length)]).ToArray());
            }
            while (_context.RegistrationInvitations.Any(x => x.Token == token));

            return token;
        }

        private async Task SendInvitationEmail(string toEmail, string registrationLink, string companyName = "")
        {
            try
            {
                var emailSettings = _configuration.GetSection("EmailSettings");

                // Log email settings (for debugging)
                Console.WriteLine($"SMTP Server: {emailSettings["SmtpServer"]}");
                Console.WriteLine($"SMTP Port: {emailSettings["SmtpPort"]}");
                Console.WriteLine($"Sender Email: {emailSettings["SenderEmail"]}");

                var smtpClient = new SmtpClient(emailSettings["SmtpServer"])
                {
                    Port = int.Parse(emailSettings["SmtpPort"]),
                    Credentials = new NetworkCredential(emailSettings["SenderEmail"], emailSettings["SenderPassword"]),
                    EnableSsl = bool.Parse(emailSettings["EnableSsl"]),
                    Timeout = 10000 // 10 seconds timeout
                };

                var companyText = string.IsNullOrEmpty(companyName) ? "" : $" for {companyName}";

                var mailMessage = new MailMessage
                {
                    From = new MailAddress(emailSettings["SenderEmail"]),
                    Subject = "Vendor Registration Invitation",
                    Body = $@"
                <h2>Vendor Registration Invitation</h2>
                <p>You have been invited to register as a vendor{companyText}.</p>
                <p>Please click the link below to complete your registration:</p>
                <p><a href='{registrationLink}'>Register as Vendor</a></p>
                <p><strong>This link will expire in 7 days.</strong></p>
                <p>If you did not request this invitation, please ignore this email.</p>
                <hr>
                <p style='color: #666; font-size: 12px;'>This is an automated message, please do not reply.</p>
            ",
                    IsBodyHtml = true,
                };

                mailMessage.To.Add(toEmail);

                await smtpClient.SendMailAsync(mailMessage);
            }
            catch (SmtpException smtpEx)
            {
                // Log the SMTP error
                Console.WriteLine($"SMTP Error: {smtpEx.StatusCode} - {smtpEx.Message}");
                throw new Exception($"Email failed: {smtpEx.Message}", smtpEx);
            }
            catch (Exception ex)
            {
                // Log the general error
                Console.WriteLine($"Email sending failed: {ex.Message}");
                throw new Exception($"Email failed: {ex.Message}", ex);
            }
        }

        public IActionResult Invitations()
        {
            if (HttpContext.Session.GetString("AdminUser") == null)
                return RedirectToAction("Login");

            var invitations = _context.RegistrationInvitations
                .OrderByDescending(x => x.CreatedAt)
                .ToList();

            return View(invitations);
        }

        [HttpPost]
        public async Task<IActionResult> ResendInvitation(int id)
        {
            if (HttpContext.Session.GetString("AdminUser") == null)
                return RedirectToAction("Login");

            var invitation = _context.RegistrationInvitations.Find(id);
            if (invitation == null)
                return NotFound();

            invitation.Token = GenerateUniqueToken();
            invitation.ExpiryDate = DateTime.Now.AddDays(7);
            invitation.CreatedAt = DateTime.Now;
            invitation.Status = "Pending";
            invitation.IsUsed = false;

            await _context.SaveChangesAsync();

            var registrationLink = Url.Action("RegisterWithToken", "Vendor",
                new { token = invitation.Token }, protocol: HttpContext.Request.Scheme);

            await SendInvitationEmail(invitation.Email, registrationLink, invitation.CompanyName);

            TempData["SuccessMessage"] = "Invitation resent successfully!";
            return RedirectToAction("Invitations");
        }

        [HttpPost]
        public async Task<IActionResult> DeleteInvitation(int id)
        {
            if (HttpContext.Session.GetString("AdminUser") == null)
                return RedirectToAction("Login");

            var invitation = _context.RegistrationInvitations.Find(id);
            if (invitation != null)
            {
                _context.RegistrationInvitations.Remove(invitation);
                await _context.SaveChangesAsync();
                TempData["SuccessMessage"] = "Invitation deleted successfully!";
            }

            return RedirectToAction("Invitations");
        }

        public IActionResult TestEmail()
        {
            try
            {
                var testLink = "https://localhost:7001/Vendor/RegisterWithToken?token=test123";
                SendInvitationEmail("your-test-email@gmail.com", testLink, "Test Company").Wait();
                return Content("Email sent successfully! Check your inbox.");
            }
            catch (Exception ex)
            {
                return Content($"Error: {ex.Message}");
            }
        }

        //Generate Link Manually

        // GET: Generate Manual Link
        public IActionResult GenerateLink()
        {
            if (HttpContext.Session.GetString("AdminUser") == null)
                return RedirectToAction("Login");

            return View(new GenerateLinkVM());
        }

        // POST: Generate Manual Link
        [HttpPost]
        public async Task<IActionResult> GenerateLink(GenerateLinkVM model)
        {
            if (HttpContext.Session.GetString("AdminUser") == null)
                return RedirectToAction("Login");

            if (!ModelState.IsValid)
                return View(model);

            try
            {
                // Generate unique token
                var token = GenerateUniqueToken();

                // Create invitation with manual link type (no email)
                var invitation = new RegistrationInvitation
                {
                    Email = "manual-" + Guid.NewGuid().ToString() + "@manual.link", // Dummy email for manual links
                    Token = token,
                    CompanyName = model.CompanyName,
                    ExpiryDate = DateTime.Now.AddDays(model.ExpiryDays),
                    IsUsed = false,
                    CreatedAt = DateTime.Now,
                    Status = "Pending",
                    LinkType = "Manual"
                };

                _context.RegistrationInvitations.Add(invitation);
                await _context.SaveChangesAsync();

                // Generate registration link
                var registrationLink = Url.Action("RegisterWithToken", "Vendor",
                    new { token = token }, protocol: HttpContext.Request.Scheme);

                // Store link in TempData to show on next page
                TempData["GeneratedLink"] = registrationLink;
                TempData["ExpiryDate"] = invitation.ExpiryDate.ToString("dd-MMM-yyyy HH:mm");
                TempData["Token"] = token;

                return RedirectToAction("LinkGenerated");
            }
            catch (Exception ex)
            {
                ModelState.AddModelError("", $"Error generating link: {ex.Message}");
                return View(model);
            }
        }

        // Show generated link
        public IActionResult LinkGenerated()
        {
            if (HttpContext.Session.GetString("AdminUser") == null)
                return RedirectToAction("Login");

            if (TempData["GeneratedLink"] == null)
                return RedirectToAction("GenerateLink");

            return View();
        }

        // API endpoint to get link details (for AJAX copy)
        [HttpGet]
        public IActionResult GetLinkDetails(string token)
        {
            if (HttpContext.Session.GetString("AdminUser") == null)
                return Unauthorized();

            var invitation = _context.RegistrationInvitations
                .FirstOrDefault(x => x.Token == token);

            if (invitation == null)
                return NotFound();

            var registrationLink = Url.Action("RegisterWithToken", "Vendor",
                new { token = token }, protocol: HttpContext.Request.Scheme);

            return Json(new
            {
                link = registrationLink,
                expiryDate = invitation.ExpiryDate.ToString("dd-MMM-yyyy HH:mm"),
                companyName = invitation.CompanyName,
                status = invitation.Status
            });
        }
    }
}