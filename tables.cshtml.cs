using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using Inventory_Management.Models;
using Inventory_Management.Data;
using Inventory_Management.Helpers;
using System.IO;
using OfficeOpenXml;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;

namespace Inventory_Management.Pages
{
    public class tablesModel : PageModel
    {
        private readonly ApplicationDbContext _context;
        private readonly ILogger<tablesModel> _logger;

        public tablesModel(ApplicationDbContext context, ILogger<tablesModel> logger)
        {
            _context = context;
            _logger = logger;
        }

        public List<Asset> Assets { get; set; } = new List<Asset>();
        public List<Assignment> Assignments { get; set; } = new List<Assignment>();
        public Dictionary<int, string> AssetAges { get; set; } = new Dictionary<int, string>();
        public Dictionary<int, int> AssetAgeYears { get; set; } = new Dictionary<int, int>();
        public List<SelectListItem> AvailableAssets { get; set; } = new List<SelectListItem>();
        public List<SelectListItem> AvailableEmployees { get; set; } = new List<SelectListItem>();

        public async Task<IActionResult> OnGetAsync()
        {
            try
            {
                _logger.LogInformation("Loading tables data...");

                // Check authentication
                if (!SessionHelper.IsAuthenticated(HttpContext))
                {
                    return RedirectToPage("/SignIn");
                }

                // Load Assets
                Assets = await _context.Assets
                    .Include(a => a.Assignments)
                        .ThenInclude(a => a.Employee)
                    .OrderBy(a => a.AssetID)
                    .ToListAsync();

                _logger.LogInformation($"Loaded {Assets.Count} assets");

                // Calculate ages for all assets
                foreach (var asset in Assets)
                {
                    var (ageString, ageYears) = CalculateAssetAge(asset);
                    AssetAges[asset.AssetID] = ageString;
                    AssetAgeYears[asset.AssetID] = ageYears;
                }

                // Load Assignments
                Assignments = await _context.Assignments
                    .Include(a => a.Asset)
                    .Include(a => a.Employee)
                    .Include(a => a.Admin)
                    .OrderBy(a => a.AssetID)
                    .ToListAsync();

                _logger.LogInformation($"Loaded {Assignments.Count} assignments");

                // Load available assets for dropdown
                AvailableAssets = await _context.Assets
                    .OrderBy(a => a.AssetName)
                    .Select(a => new SelectListItem
                    {
                        Value = a.AssetID.ToString(),
                        Text = $"{a.AssetTag} - {a.AssetName}"
                    })
                    .ToListAsync();

                // Load available employees for dropdown
                AvailableEmployees = await _context.Employees
                    .OrderBy(e => e.EmployeeName)
                    .Select(e => new SelectListItem
                    {
                        Value = e.EmployeeID.ToString(),
                        Text = e.EmployeeName ?? "Unknown"
                    })
                    .ToListAsync();

                return Page();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error loading tables data");

                // Initialize empty lists to prevent null reference errors
                Assets = new List<Asset>();
                Assignments = new List<Assignment>();
                AssetAges = new Dictionary<int, string>();
                AssetAgeYears = new Dictionary<int, int>();
                AvailableAssets = new List<SelectListItem>();
                AvailableEmployees = new List<SelectListItem>();

                TempData["ErrorMessage"] = $"Error loading data: {ex.Message}";
                return Page();
            }
        }

        public async Task<IActionResult> OnPostSaveAssetAsync([FromBody] Asset asset)
        {
            try
            {
                if (asset == null)
                    return new JsonResult(new { success = false, message = "Invalid data." });

                if (string.IsNullOrWhiteSpace(asset.AssetName))
                    return new JsonResult(new { success = false, message = "Asset Name is required." });

                // Set AssetTag to empty string if null
                asset.AssetTag ??= string.Empty;

                // Get current user from session
                var currentUser = HttpContext.Session.GetString("Username") ?? "System";

                // Calculate age if purchase date is provided
                if (asset.PurchaseDate.HasValue)
                {
                    var age = CalculateAgeFromDate(asset.PurchaseDate.Value);
                    asset.Age = $"{age.years} yrs {age.months} months";
                }

                if (asset.AssetID == 0)
                {
                    // Adding new asset
                    asset.LastUpdated = DateTime.Now;
                    asset.UpdatedBy = currentUser;

                    // Check for duplicate asset tag only if it's provided
                    if (!string.IsNullOrWhiteSpace(asset.AssetTag))
                    {
                        var duplicate = await _context.Assets
                            .FirstOrDefaultAsync(x => x.AssetTag == asset.AssetTag);

                        if (duplicate != null)
                        {
                            return new JsonResult(new
                            {
                                success = false,
                                message = $"Asset Tag '{asset.AssetTag}' already exists."
                            });
                        }
                    }

                    _context.Assets.Add(asset);
                }
                else
                {
                    // Updating existing asset
                    var existingAsset = await _context.Assets.FindAsync(asset.AssetID);
                    if (existingAsset == null)
                    {
                        return new JsonResult(new { success = false, message = "Asset not found." });
                    }

                    // Check for duplicate asset tag only if it's provided and changed
                    if (!string.IsNullOrWhiteSpace(asset.AssetTag) &&
                        asset.AssetTag != existingAsset.AssetTag)
                    {
                        var duplicate = await _context.Assets
                            .FirstOrDefaultAsync(x => x.AssetTag == asset.AssetTag &&
                                                      x.AssetID != asset.AssetID);

                        if (duplicate != null)
                        {
                            return new JsonResult(new
                            {
                                success = false,
                                message = $"Asset Tag '{asset.AssetTag}' already exists."
                            });
                        }
                    }

                    // Update all properties
                    existingAsset.AssetName = asset.AssetName;
                    existingAsset.AssetTag = asset.AssetTag;
                    existingAsset.Type = asset.Type;
                    existingAsset.Domain = asset.Domain;
                    existingAsset.OSType = asset.OSType;
                    existingAsset.OS = asset.OS;
                    existingAsset.Model = asset.Model;
                    existingAsset.Manufacturer = asset.Manufacturer;
                    existingAsset.FortiEDR = asset.FortiEDR;
                    existingAsset.IPAddress = asset.IPAddress;
                    existingAsset.MACAddress = asset.MACAddress;
                    existingAsset.SerialNumber = asset.SerialNumber;
                    existingAsset.Area = asset.Area;
                    existingAsset.Location = asset.Location;
                    existingAsset.PurchaseDate = asset.PurchaseDate;
                    existingAsset.WarrantyDate = asset.WarrantyDate;
                    existingAsset.Age = asset.Age;
                    existingAsset.Remarks = asset.Remarks;
                    existingAsset.LastUpdated = DateTime.Now;
                    existingAsset.UpdatedBy = currentUser;

                    _context.Assets.Update(existingAsset);
                }

                await _context.SaveChangesAsync();

                return new JsonResult(new
                {
                    success = true,
                    message = asset.AssetID == 0 ? "Asset added successfully." : "Asset updated successfully.",
                    id = asset.AssetID
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error saving asset");
                return new JsonResult(new { success = false, message = $"Error saving asset: {ex.Message}" });
            }
        }

        public async Task<IActionResult> OnPostSaveAssignmentAsync([FromBody] SaveAssignmentRequest request)
        {
            try
            {
                if (request == null)
                    return new JsonResult(new { success = false, message = "Invalid assignment." });

                if (request.AssetID <= 0)
                    return new JsonResult(new { success = false, message = "Please select an asset." });

                if (string.IsNullOrWhiteSpace(request.EmployeeName))
                    return new JsonResult(new { success = false, message = "Please enter employee name." });

                // Get current user from session
                var currentUser = HttpContext.Session.GetString("Username") ?? "System";

                // Check if asset exists
                var assetExists = await _context.Assets.AnyAsync(a => a.AssetID == request.AssetID);
                if (!assetExists)
                {
                    return new JsonResult(new { success = false, message = "Selected asset does not exist." });
                }

                // Find or create employee
                Employee employee;
                if (request.EmployeeID > 0)
                {
                    // Editing existing assignment - check if employee exists
                    employee = await _context.Employees.FindAsync(request.EmployeeID);
                    if (employee == null)
                    {
                        return new JsonResult(new { success = false, message = "Employee not found." });
                    }

                    // Update employee name if changed
                    if (employee.EmployeeName != request.EmployeeName)
                    {
                        employee.EmployeeName = request.EmployeeName;
                        employee.LastUpdated = DateTime.Now;
                        employee.UpdatedBy = currentUser;
                        _context.Employees.Update(employee);
                    }
                }
                else
                {
                    // Creating new assignment - check if employee exists by name
                    employee = await _context.Employees.FirstOrDefaultAsync(e => e.EmployeeName == request.EmployeeName);

                    if (employee == null)
                    {
                        // Create new employee
                        employee = new Employee
                        {
                            EmployeeName = request.EmployeeName,
                            LastUpdated = DateTime.Now,
                            UpdatedBy = currentUser
                        };
                        _context.Employees.Add(employee);
                        await _context.SaveChangesAsync();
                    }
                }

                // Check if this assignment already exists
                var existingAssignment = await _context.Assignments
                    .FirstOrDefaultAsync(a => a.AssetID == request.AssetID &&
                                              a.EmployeeID == employee.EmployeeID);

                if (existingAssignment != null)
                {
                    // Update existing assignment
                    existingAssignment.Status = string.IsNullOrWhiteSpace(request.Status) ? "Active" : request.Status;
                    existingAssignment.AdminID = request.AdminID;
                    existingAssignment.LastUpdated = DateTime.Now;
                    existingAssignment.UpdatedBy = currentUser;

                    _context.Assignments.Update(existingAssignment);
                    await _context.SaveChangesAsync();
                    return new JsonResult(new { success = true, message = "Assignment updated successfully." });
                }
                else
                {
                    // For new assignment, check if asset is already assigned to someone else with Active status
                    if (request.Status == "Active")
                    {
                        var activeAssignment = await _context.Assignments
                            .Include(a => a.Employee)
                            .FirstOrDefaultAsync(a => a.AssetID == request.AssetID &&
                                                      a.Status == "Active");

                        if (activeAssignment != null)
                        {
                            return new JsonResult(new
                            {
                                success = false,
                                message = $"Asset is already actively assigned to {activeAssignment.Employee?.EmployeeName ?? "another employee"}. Please set the current assignment to Inactive first."
                            });
                        }
                    }

                    // Create new assignment
                    var newAssignment = new Assignment
                    {
                        AssetID = request.AssetID,
                        EmployeeID = employee.EmployeeID,
                        Status = string.IsNullOrWhiteSpace(request.Status) ? "Active" : request.Status,
                        AdminID = request.AdminID,
                        LastUpdated = DateTime.Now,
                        UpdatedBy = currentUser
                    };

                    _context.Assignments.Add(newAssignment);
                    await _context.SaveChangesAsync();
                    return new JsonResult(new { success = true, message = "Assignment created successfully." });
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error saving assignment");
                return new JsonResult(new { success = false, message = $"Error saving assignment: {ex.Message}" });
            }
        }

        public class SaveAssignmentRequest
        {
            public int AssetID { get; set; }
            public int EmployeeID { get; set; }
            public string EmployeeName { get; set; }
            public string Status { get; set; }
            public int? AdminID { get; set; }
        }

        public async Task<IActionResult> OnGetAssetDetailsAsync(int id)
        {
            try
            {
                var asset = await _context.Assets.FindAsync(id);

                if (asset == null)
                    return new JsonResult(new { success = false, message = "Asset not found." });

                return new JsonResult(new
                {
                    success = true,
                    data = new
                    {
                        asset.AssetID,
                        asset.AssetName,
                        asset.AssetTag,
                        asset.Type,
                        asset.Domain,
                        asset.OSType,
                        asset.OS,
                        asset.Model,
                        asset.Manufacturer,
                        asset.FortiEDR,
                        asset.IPAddress,
                        asset.MACAddress,
                        asset.SerialNumber,
                        asset.Area,
                        asset.Location,
                        purchaseDate = asset.PurchaseDate?.ToString("yyyy-MM-dd"),
                        warrantyDate = asset.WarrantyDate?.ToString("yyyy-MM-dd"),
                        age = asset.Age,
                        asset.Remarks
                    }
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, $"Error getting asset details for ID {id}");
                return new JsonResult(new { success = false, message = $"Error retrieving asset details: {ex.Message}" });
            }
        }

        public async Task<IActionResult> OnGetAssignmentDetailsAsync(int assetId, int employeeId)
        {
            try
            {
                var assignment = await _context.Assignments
                    .Include(a => a.Asset)
                    .Include(a => a.Employee)
                    .Include(a => a.Admin)
                    .FirstOrDefaultAsync(a => a.AssetID == assetId && a.EmployeeID == employeeId);

                if (assignment == null)
                    return new JsonResult(new { success = false, message = "Assignment not found." });

                return new JsonResult(new
                {
                    success = true,
                    data = new
                    {
                        assignment.AssetID,
                        assignment.EmployeeID,
                        assignment.AdminID,
                        assignment.Status,
                        assetName = assignment.Asset?.AssetName,
                        assetTag = assignment.Asset?.AssetTag,
                        employeeName = assignment.Employee?.EmployeeName
                    }
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, $"Error getting assignment details for AssetID {assetId}, EmployeeID {employeeId}");
                return new JsonResult(new { success = false, message = $"Error retrieving assignment details: {ex.Message}" });
            }
        }

        public async Task<IActionResult> OnPostDeleteAssetAsync(int id)
        {
            try
            {
                var asset = await _context.Assets
                    .Include(a => a.Assignments)
                    .FirstOrDefaultAsync(a => a.AssetID == id);

                if (asset == null)
                    return new JsonResult(new { success = false, message = "Asset not found." });

                // Check if asset has active assignments
                var activeAssignments = asset.Assignments?.Any(a => a.Status == "Active") ?? false;
                if (activeAssignments)
                {
                    return new JsonResult(new
                    {
                        success = false,
                        message = "Cannot delete asset with active assignments. Please remove or update assignments first."
                    });
                }

                _context.Assets.Remove(asset);
                await _context.SaveChangesAsync();

                return new JsonResult(new
                {
                    success = true,
                    message = $"Asset '{asset.AssetTag}' deleted successfully."
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, $"Error deleting asset ID {id}");
                return new JsonResult(new { success = false, message = $"Error deleting asset: {ex.Message}" });
            }
        }

        public async Task<IActionResult> OnPostDeleteAssignmentAsync(int assetId, int employeeId)
        {
            try
            {
                var assignment = await _context.Assignments
                    .Include(a => a.Asset)
                    .Include(a => a.Employee)
                    .FirstOrDefaultAsync(a => a.AssetID == assetId && a.EmployeeID == employeeId);

                if (assignment == null)
                    return new JsonResult(new { success = false, message = "Assignment not found." });

                var assetTag = assignment.Asset?.AssetTag ?? "Unknown";
                var employeeName = assignment.Employee?.EmployeeName ?? "Unknown";

                _context.Assignments.Remove(assignment);
                await _context.SaveChangesAsync();

                return new JsonResult(new
                {
                    success = true,
                    message = $"Assignment of {assetTag} to {employeeName} deleted successfully."
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, $"Error deleting assignment AssetID {assetId}, EmployeeID {employeeId}");
                return new JsonResult(new { success = false, message = $"Error deleting assignment: {ex.Message}" });
            }
        }

        public async Task<IActionResult> OnGetExportAssetsCsvAsync()
        {
            try
            {
                var assets = await _context.Assets
                    .OrderBy(a => a.AssetID)
                    .ToListAsync();

                var csv = new StringBuilder();
                csv.AppendLine("AssetID,AssetTag,AssetName,Type,Domain,OSType,OS,Model,Manufacturer,IPAddress,Area,MACAddress,PurchaseDate,WarrantyDate,Age,SerialNumber,Location,FortiEDR,Remarks,LastUpdated,UpdatedBy");

                foreach (var asset in assets)
                {
                    csv.AppendLine($"{asset.AssetID}," +
                        $"\"{EscapeCsv(asset.AssetTag)}\"," +
                        $"\"{EscapeCsv(asset.AssetName)}\"," +
                        $"\"{EscapeCsv(asset.Type)}\"," +
                        $"\"{EscapeCsv(asset.Domain)}\"," +
                        $"\"{EscapeCsv(asset.OSType)}\"," +
                        $"\"{EscapeCsv(asset.OS)}\"," +
                        $"\"{EscapeCsv(asset.Model)}\"," +
                        $"\"{EscapeCsv(asset.Manufacturer)}\"," +
                        $"\"{EscapeCsv(asset.IPAddress)}\"," +
                        $"\"{EscapeCsv(asset.Area)}\"," +
                        $"\"{EscapeCsv(asset.MACAddress)}\"," +
                        $"{asset.PurchaseDate?.ToString("yyyy-MM-dd") ?? ""}," +
                        $"{asset.WarrantyDate?.ToString("yyyy-MM-dd") ?? ""}," +
                        $"\"{EscapeCsv(asset.Age)}\"," +
                        $"\"{EscapeCsv(asset.SerialNumber)}\"," +
                        $"\"{EscapeCsv(asset.Location)}\"," +
                        $"\"{EscapeCsv(asset.FortiEDR)}\"," +
                        $"\"{EscapeCsv(asset.Remarks)}\"," +
                        $"{asset.LastUpdated?.ToString("yyyy-MM-dd HH:mm:ss") ?? ""}," +
                        $"\"{EscapeCsv(asset.UpdatedBy)}\"");
                }

                var bytes = Encoding.UTF8.GetBytes(csv.ToString());
                var fileName = $"Assets_Export_{DateTime.Now:yyyyMMdd_HHmmss}.csv";

                return File(bytes, "text/csv", fileName);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error exporting assets CSV");
                return new JsonResult(new { success = false, message = $"Error exporting assets to CSV: {ex.Message}" });
            }
        }

        public async Task<IActionResult> OnGetExportAssignmentsCsvAsync()
        {
            try
            {
                var assignments = await _context.Assignments
                    .Include(a => a.Asset)
                    .Include(a => a.Employee)
                    .Include(a => a.Admin)
                    .OrderBy(a => a.AssetID)
                    .ToListAsync();

                var csv = new StringBuilder();
                csv.AppendLine("AssetID,AssetTag,AssetName,EmployeeID,EmployeeName,Status,AdminName,LastUpdated,UpdatedBy");

                foreach (var assignment in assignments)
                {
                    csv.AppendLine($"{assignment.AssetID}," +
                        $"\"{EscapeCsv(assignment.Asset?.AssetTag)}\"," +
                        $"\"{EscapeCsv(assignment.Asset?.AssetName)}\"," +
                        $"{assignment.EmployeeID}," +
                        $"\"{EscapeCsv(assignment.Employee?.EmployeeName)}\"," +
                        $"\"{EscapeCsv(assignment.Status)}\"," +
                        $"\"{EscapeCsv(assignment.Admin?.FullName)}\"," +
                        $"{assignment.LastUpdated?.ToString("yyyy-MM-dd HH:mm:ss") ?? ""}," +
                        $"\"{EscapeCsv(assignment.UpdatedBy)}\"");
                }

                var bytes = Encoding.UTF8.GetBytes(csv.ToString());
                var fileName = $"Assignments_Export_{DateTime.Now:yyyyMMdd_HHmmss}.csv";

                return File(bytes, "text/csv", fileName);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error exporting assignments CSV");
                return new JsonResult(new { success = false, message = $"Error exporting assignments to CSV: {ex.Message}" });
            }
        }

        public IActionResult OnGetDownloadAssetTemplate()
        {
            try
            {
                ExcelPackage.LicenseContext = LicenseContext.NonCommercial;

                using (var package = new ExcelPackage())
                {
                    var worksheet = package.Workbook.Worksheets.Add("AssetTemplate");

                    // Add headers
                    string[] headers = {
                        "AssetName", "AssetTag", "Type", "Model", "Manufacturer",
                        "SerialNumber", "IPAddress", "MACAddress", "Area", "Location",
                        "PurchaseDate", "WarrantyDate", "Remarks", "Domain", "OSType",
                        "OS", "FortiEDR"
                    };

                    for (int i = 0; i < headers.Length; i++)
                    {
                        worksheet.Cells[1, i + 1].Value = headers[i];
                        worksheet.Cells[1, i + 1].Style.Font.Bold = true;
                        worksheet.Cells[1, i + 1].Style.Fill.PatternType = OfficeOpenXml.Style.ExcelFillStyle.Solid;
                        worksheet.Cells[1, i + 1].Style.Fill.BackgroundColor.SetColor(System.Drawing.Color.LightBlue);
                        worksheet.Cells[1, i + 1].Style.HorizontalAlignment = OfficeOpenXml.Style.ExcelHorizontalAlignment.Center;
                    }

                    // Add example data
                    worksheet.Cells[2, 1].Value = "Dell Laptop - John";
                    worksheet.Cells[2, 2].Value = "IT-001";
                    worksheet.Cells[2, 3].Value = "Laptop";
                    worksheet.Cells[2, 4].Value = "Latitude 5420";
                    worksheet.Cells[2, 5].Value = "Dell";
                    worksheet.Cells[2, 6].Value = "ABC123456";
                    worksheet.Cells[2, 7].Value = "192.168.1.100";
                    worksheet.Cells[2, 8].Value = "00:1B:44:11:3A:B7";
                    worksheet.Cells[2, 9].Value = "IT Department";
                    worksheet.Cells[2, 10].Value = "Building A, Floor 3";
                    worksheet.Cells[2, 11].Value = DateTime.Now.AddYears(-1).ToString("yyyy-MM-dd");
                    worksheet.Cells[2, 12].Value = DateTime.Now.AddYears(2).ToString("yyyy-MM-dd");
                    worksheet.Cells[2, 13].Value = "Assigned to John Doe";
                    worksheet.Cells[2, 14].Value = "company.local";
                    worksheet.Cells[2, 15].Value = "Windows";
                    worksheet.Cells[2, 16].Value = "Windows 11 Pro";
                    worksheet.Cells[2, 17].Value = "Completed";

                    // Auto-fit columns
                    worksheet.Cells[worksheet.Dimension.Address].AutoFitColumns();

                    var stream = new MemoryStream();
                    package.SaveAs(stream);
                    stream.Position = 0;

                    return File(stream, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
                        $"Asset_Import_Template_{DateTime.Now:yyyyMMdd}.xlsx");
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error creating asset template");
                return new JsonResult(new { success = false, message = $"Error creating template: {ex.Message}" });
            }
        }

        public IActionResult OnGetDownloadAssignmentTemplate()
        {
            try
            {
                ExcelPackage.LicenseContext = LicenseContext.NonCommercial;

                using (var package = new ExcelPackage())
                {
                    var worksheet = package.Workbook.Worksheets.Add("AssignmentTemplate");

                    // Add headers
                    string[] headers = { "AssetTag", "EmployeeName", "Status" };

                    for (int i = 0; i < headers.Length; i++)
                    {
                        worksheet.Cells[1, i + 1].Value = headers[i];
                        worksheet.Cells[1, i + 1].Style.Font.Bold = true;
                        worksheet.Cells[1, i + 1].Style.Fill.PatternType = OfficeOpenXml.Style.ExcelFillStyle.Solid;
                        worksheet.Cells[1, i + 1].Style.Fill.BackgroundColor.SetColor(System.Drawing.Color.LightBlue);
                        worksheet.Cells[1, i + 1].Style.HorizontalAlignment = OfficeOpenXml.Style.ExcelHorizontalAlignment.Center;
                    }

                    // Add example data
                    worksheet.Cells[2, 1].Value = "IT-001";
                    worksheet.Cells[2, 2].Value = "John Doe";
                    worksheet.Cells[2, 3].Value = "Active";

                    // Auto-fit columns
                    worksheet.Cells[worksheet.Dimension.Address].AutoFitColumns();

                    var stream = new MemoryStream();
                    package.SaveAs(stream);
                    stream.Position = 0;

                    return File(stream, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
                        $"Assignment_Import_Template_{DateTime.Now:yyyyMMdd}.xlsx");
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error creating assignment template");
                return new JsonResult(new { success = false, message = $"Error creating template: {ex.Message}" });
            }
        }

        public async Task<IActionResult> OnPostPreviewExcelAsync()
        {
            try
            {
                var file = Request.Form.Files["file"];
                var type = Request.Form["type"].ToString();

                if (file == null || file.Length == 0)
                    return new JsonResult(new { success = false, message = "No file uploaded" });

                using (var stream = new MemoryStream())
                {
                    await file.CopyToAsync(stream);

                    if (type == "assets")
                    {
                        return PreviewAssetsExcel(stream);
                    }
                    else
                    {
                        return PreviewAssignmentsExcel(stream);
                    }
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error previewing Excel file");
                return new JsonResult(new { success = false, message = $"Error previewing file: {ex.Message}" });
            }
        }

        private IActionResult PreviewAssetsExcel(Stream stream)
        {
            try
            {
                ExcelPackage.LicenseContext = LicenseContext.NonCommercial;

                using (var package = new ExcelPackage(stream))
                {
                    var worksheet = package.Workbook.Worksheets.FirstOrDefault();
                    if (worksheet == null)
                        return new JsonResult(new { success = false, message = "No worksheets found" });

                    var rows = new List<Dictionary<string, object>>();
                    var columns = new List<string>();

                    // Get headers (first row)
                    int colCount = worksheet.Dimension?.Columns ?? 0;
                    for (int col = 1; col <= colCount; col++)
                    {
                        var header = worksheet.Cells[1, col].Text?.Trim();
                        if (!string.IsNullOrEmpty(header))
                        {
                            columns.Add(header);
                        }
                    }

                    if (columns.Count == 0)
                        return new JsonResult(new { success = false, message = "No columns found in Excel file" });

                    // Process rows
                    int rowCount = worksheet.Dimension?.Rows ?? 0;
                    for (int row = 2; row <= rowCount; row++)
                    {
                        var rowData = new Dictionary<string, object>();
                        bool hasData = false;

                        for (int col = 1; col <= columns.Count; col++)
                        {
                            var cellValue = worksheet.Cells[row, col].Text?.Trim();
                            rowData[columns[col - 1]] = cellValue ?? "";

                            if (!string.IsNullOrEmpty(cellValue))
                                hasData = true;
                        }

                        if (hasData)
                        {
                            // Determine if this is new or existing asset
                            var serialNumber = rowData.ContainsKey("SerialNumber") ? rowData["SerialNumber"].ToString() : "";
                            var assetTag = rowData.ContainsKey("AssetTag") ? rowData["AssetTag"].ToString() : "";

                            bool isExisting = false;

                            if (!string.IsNullOrEmpty(serialNumber))
                            {
                                isExisting = _context.Assets.Any(a => a.SerialNumber == serialNumber);
                            }
                            else if (!string.IsNullOrEmpty(assetTag))
                            {
                                isExisting = _context.Assets.Any(a => a.AssetTag == assetTag);
                            }

                            rowData["status"] = isExisting ? "update" : "new";

                            // Validate required fields
                            if (string.IsNullOrEmpty(rowData["AssetName"]?.ToString()))
                            {
                                rowData["status"] = "error";
                                rowData["error"] = "AssetName is required";
                            }

                            rows.Add(rowData);
                        }
                    }

                    return new JsonResult(new
                    {
                        success = true,
                        data = rows,
                        columns = columns,
                        totalRows = rows.Count
                    });
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error parsing assets Excel");
                return new JsonResult(new { success = false, message = $"Error parsing Excel file: {ex.Message}" });
            }
        }

        private IActionResult PreviewAssignmentsExcel(Stream stream)
        {
            try
            {
                ExcelPackage.LicenseContext = LicenseContext.NonCommercial;

                using (var package = new ExcelPackage(stream))
                {
                    var worksheet = package.Workbook.Worksheets.FirstOrDefault();
                    if (worksheet == null)
                        return new JsonResult(new { success = false, message = "No worksheets found" });

                    var rows = new List<Dictionary<string, object>>();
                    var columns = new List<string>();

                    // Get headers
                    int colCount = worksheet.Dimension?.Columns ?? 0;
                    for (int col = 1; col <= colCount; col++)
                    {
                        var header = worksheet.Cells[1, col].Text?.Trim();
                        if (!string.IsNullOrEmpty(header))
                        {
                            columns.Add(header);
                        }
                    }

                    if (columns.Count == 0)
                        return new JsonResult(new { success = false, message = "No columns found in Excel file" });

                    // Process rows
                    int rowCount = worksheet.Dimension?.Rows ?? 0;
                    for (int row = 2; row <= rowCount; row++)
                    {
                        var rowData = new Dictionary<string, object>();
                        bool hasData = false;

                        for (int col = 1; col <= columns.Count; col++)
                        {
                            var cellValue = worksheet.Cells[row, col].Text?.Trim();
                            rowData[columns[col - 1]] = cellValue ?? "";

                            if (!string.IsNullOrEmpty(cellValue))
                                hasData = true;
                        }

                        if (hasData)
                        {
                            // Validate required fields
                            var assetTag = rowData.ContainsKey("AssetTag") ? rowData["AssetTag"].ToString() : "";
                            var employeeName = rowData.ContainsKey("EmployeeName") ? rowData["EmployeeName"].ToString() : "";

                            if (string.IsNullOrEmpty(assetTag) || string.IsNullOrEmpty(employeeName))
                            {
                                rowData["status"] = "error";
                                rowData["error"] = "AssetTag and EmployeeName are required";
                            }
                            else
                            {
                                // Check if assignment exists
                                var asset = _context.Assets.FirstOrDefault(a => a.AssetTag == assetTag);
                                if (asset != null)
                                {
                                    var employee = _context.Employees.FirstOrDefault(e => e.EmployeeName == employeeName);
                                    if (employee != null)
                                    {
                                        var existingAssignment = _context.Assignments
                                            .FirstOrDefault(a => a.AssetID == asset.AssetID && a.EmployeeID == employee.EmployeeID);

                                        rowData["status"] = existingAssignment != null ? "update" : "new";
                                    }
                                    else
                                    {
                                        rowData["status"] = "new";
                                    }
                                }
                                else
                                {
                                    rowData["status"] = "error";
                                    rowData["error"] = $"Asset with tag '{assetTag}' not found";
                                }
                            }

                            rows.Add(rowData);
                        }
                    }

                    return new JsonResult(new
                    {
                        success = true,
                        data = rows,
                        columns = columns,
                        totalRows = rows.Count
                    });
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error parsing assignments Excel");
                return new JsonResult(new { success = false, message = $"Error parsing Excel file: {ex.Message}" });
            }
        }

        public async Task<IActionResult> OnPostImportExcelAsync()
        {
            try
            {
                var file = Request.Form.Files["file"];
                var type = Request.Form["type"].ToString();
                var importMode = Request.Form["importMode"].ToString();
                var updateStrategy = Request.Form["updateStrategy"].ToString();
                var skipErrors = bool.Parse(Request.Form["skipErrors"].ToString());

                if (file == null || file.Length == 0)
                    return new JsonResult(new { success = false, message = "No file uploaded" });

                using (var stream = new MemoryStream())
                {
                    await file.CopyToAsync(stream);

                    if (type == "assets")
                    {
                        return await ImportAssetsExcel(stream, importMode, updateStrategy, skipErrors);
                    }
                    else
                    {
                        return await ImportAssignmentsExcel(stream, importMode, updateStrategy, skipErrors);
                    }
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error importing Excel");
                return new JsonResult(new { success = false, message = $"Error importing file: {ex.Message}" });
            }
        }

        private async Task<IActionResult> ImportAssetsExcel(Stream stream, string importMode, string updateStrategy, bool skipErrors)
        {
            var stats = new ImportStats();

            try
            {
                ExcelPackage.LicenseContext = LicenseContext.NonCommercial;

                using (var package = new ExcelPackage(stream))
                {
                    var worksheet = package.Workbook.Worksheets.FirstOrDefault();
                    if (worksheet == null)
                        return new JsonResult(new { success = false, message = "No worksheets found" });

                    // Get current user
                    var currentUser = HttpContext.Session.GetString("Username") ?? "System";

                    int rowCount = worksheet.Dimension?.Rows ?? 0;
                    for (int row = 2; row <= rowCount; row++)
                    {
                        try
                        {
                            var asset = new Asset();
                            var hasData = false;

                            // Read data from Excel
                            for (int col = 1; col <= (worksheet.Dimension?.Columns ?? 0); col++)
                            {
                                var header = worksheet.Cells[1, col].Text?.Trim();
                                var value = worksheet.Cells[row, col].Text?.Trim();

                                if (!string.IsNullOrEmpty(header) && !string.IsNullOrEmpty(value))
                                {
                                    hasData = true;
                                    SetAssetProperty(asset, header, value);
                                }
                            }

                            if (!hasData) continue;

                            stats.Total++;

                            // Validate required fields
                            if (string.IsNullOrEmpty(asset.AssetName))
                            {
                                stats.Errors++;
                                if (!skipErrors) continue;
                            }

                            // Set tracking fields
                            asset.LastUpdated = DateTime.Now;
                            asset.UpdatedBy = currentUser;

                            // Find existing asset
                            Asset existingAsset = null;
                            if (!string.IsNullOrEmpty(asset.SerialNumber))
                            {
                                existingAsset = await _context.Assets
                                    .FirstOrDefaultAsync(a => a.SerialNumber == asset.SerialNumber);
                            }

                            if (existingAsset == null && !string.IsNullOrEmpty(asset.AssetTag))
                            {
                                existingAsset = await _context.Assets
                                    .FirstOrDefaultAsync(a => a.AssetTag == asset.AssetTag);
                            }

                            // Apply import mode logic
                            if (existingAsset != null)
                            {
                                if (importMode == "add_only")
                                {
                                    stats.Skipped++;
                                    continue;
                                }

                                // Update existing asset
                                if (updateStrategy == "all")
                                {
                                    UpdateAssetFromExcel(existingAsset, asset, true);
                                }
                                else if (updateStrategy == "non_blank")
                                {
                                    UpdateAssetFromExcel(existingAsset, asset, false);
                                }

                                existingAsset.LastUpdated = DateTime.Now;
                                existingAsset.UpdatedBy = currentUser;

                                _context.Assets.Update(existingAsset);
                                stats.Updated++;
                            }
                            else
                            {
                                if (importMode == "update_only")
                                {
                                    stats.Skipped++;
                                    continue;
                                }

                                // Add new asset
                                _context.Assets.Add(asset);
                                stats.Added++;
                            }

                            await _context.SaveChangesAsync();
                        }
                        catch (Exception ex)
                        {
                            stats.Errors++;
                            _logger.LogError(ex, $"Error importing asset row {row}");
                            if (!skipErrors)
                            {
                                return new JsonResult(new
                                {
                                    success = false,
                                    message = $"Error on row {row}: {ex.Message}",
                                    stats = stats
                                });
                            }
                        }
                    }
                }

                return new JsonResult(new
                {
                    success = true,
                    message = "Import completed successfully",
                    stats = stats
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error importing assets Excel");
                return new JsonResult(new { success = false, message = $"Error importing assets: {ex.Message}" });
            }
        }

        private async Task<IActionResult> ImportAssignmentsExcel(Stream stream, string importMode, string updateStrategy, bool skipErrors)
        {
            var stats = new ImportStats();

            try
            {
                ExcelPackage.LicenseContext = LicenseContext.NonCommercial;

                using (var package = new ExcelPackage(stream))
                {
                    var worksheet = package.Workbook.Worksheets.FirstOrDefault();
                    if (worksheet == null)
                        return new JsonResult(new { success = false, message = "No worksheets found" });

                    // Get current user
                    var currentUser = HttpContext.Session.GetString("Username") ?? "System";

                    int rowCount = worksheet.Dimension?.Rows ?? 0;
                    for (int row = 2; row <= rowCount; row++)
                    {
                        try
                        {
                            string assetTag = "";
                            string employeeName = "";
                            string status = "Active";

                            // Read data from Excel
                            for (int col = 1; col <= (worksheet.Dimension?.Columns ?? 0); col++)
                            {
                                var header = worksheet.Cells[1, col].Text?.Trim();
                                var value = worksheet.Cells[row, col].Text?.Trim();

                                if (string.IsNullOrEmpty(header) || string.IsNullOrEmpty(value))
                                    continue;

                                switch (header.ToLower())
                                {
                                    case "assettag":
                                        assetTag = value;
                                        break;
                                    case "employeename":
                                        employeeName = value;
                                        break;
                                    case "status":
                                        status = value;
                                        break;
                                }
                            }

                            if (string.IsNullOrEmpty(assetTag) || string.IsNullOrEmpty(employeeName))
                            {
                                stats.Errors++;
                                if (!skipErrors) continue;
                            }

                            stats.Total++;

                            // Find asset
                            var asset = await _context.Assets.FirstOrDefaultAsync(a => a.AssetTag == assetTag);
                            if (asset == null)
                            {
                                stats.Errors++;
                                if (!skipErrors) continue;
                            }

                            // Find or create employee
                            var employee = await _context.Employees.FirstOrDefaultAsync(e => e.EmployeeName == employeeName);
                            if (employee == null)
                            {
                                employee = new Employee
                                {
                                    EmployeeName = employeeName,
                                    LastUpdated = DateTime.Now,
                                    UpdatedBy = currentUser
                                };
                                _context.Employees.Add(employee);
                                await _context.SaveChangesAsync();
                            }

                            // Find existing assignment
                            var existingAssignment = await _context.Assignments
                                .FirstOrDefaultAsync(a => a.AssetID == asset.AssetID && a.EmployeeID == employee.EmployeeID);

                            if (existingAssignment != null)
                            {
                                if (importMode == "add_only")
                                {
                                    stats.Skipped++;
                                    continue;
                                }

                                // Update existing assignment
                                existingAssignment.Status = status;
                                existingAssignment.LastUpdated = DateTime.Now;
                                existingAssignment.UpdatedBy = currentUser;

                                _context.Assignments.Update(existingAssignment);
                                stats.Updated++;
                            }
                            else
                            {
                                if (importMode == "update_only")
                                {
                                    stats.Skipped++;
                                    continue;
                                }

                                // Create new assignment
                                var newAssignment = new Assignment
                                {
                                    AssetID = asset.AssetID,
                                    EmployeeID = employee.EmployeeID,
                                    Status = status,
                                    LastUpdated = DateTime.Now,
                                    UpdatedBy = currentUser
                                };

                                _context.Assignments.Add(newAssignment);
                                stats.Added++;
                            }

                            await _context.SaveChangesAsync();
                        }
                        catch (Exception ex)
                        {
                            stats.Errors++;
                            _logger.LogError(ex, $"Error importing assignment row {row}");
                            if (!skipErrors)
                            {
                                return new JsonResult(new
                                {
                                    success = false,
                                    message = $"Error on row {row}: {ex.Message}",
                                    stats = stats
                                });
                            }
                        }
                    }
                }

                return new JsonResult(new
                {
                    success = true,
                    message = "Import completed successfully",
                    stats = stats
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error importing assignments Excel");
                return new JsonResult(new { success = false, message = $"Error importing assignments: {ex.Message}" });
            }
        }

        // Helper methods
        private (string, int) CalculateAssetAge(Asset asset)
        {
            if (!asset.PurchaseDate.HasValue)
                return ("N/A", 0);

            var (years, months) = CalculateAgeFromDate(asset.PurchaseDate.Value);
            return ($"{years} yrs {months} months", years);
        }

        private (int years, int months) CalculateAgeFromDate(DateTime date)
        {
            var now = DateTime.Now;
            int years = now.Year - date.Year;
            int months = now.Month - date.Month;

            if (months < 0)
            {
                years--;
                months += 12;
            }

            return (years, months);
        }

        private string EscapeCsv(string value)
        {
            if (string.IsNullOrEmpty(value))
                return "";

            return value.Replace("\"", "\"\"");
        }

        private void SetAssetProperty(Asset asset, string propertyName, string value)
        {
            if (string.IsNullOrEmpty(value)) return;

            switch (propertyName.ToLower())
            {
                case "assetname":
                    asset.AssetName = value;
                    break;
                case "assettag":
                    asset.AssetTag = value;
                    break;
                case "type":
                    asset.Type = value;
                    break;
                case "model":
                    asset.Model = value;
                    break;
                case "manufacturer":
                    asset.Manufacturer = value;
                    break;
                case "serialnumber":
                    asset.SerialNumber = value;
                    break;
                case "ipaddress":
                    asset.IPAddress = value;
                    break;
                case "macaddress":
                    asset.MACAddress = value;
                    break;
                case "area":
                    asset.Area = value;
                    break;
                case "location":
                    asset.Location = value;
                    break;
                case "purchasedate":
                    if (DateTime.TryParse(value, out DateTime purchaseDate))
                        asset.PurchaseDate = purchaseDate;
                    break;
                case "warrantydate":
                    if (DateTime.TryParse(value, out DateTime warrantyDate))
                        asset.WarrantyDate = warrantyDate;
                    break;
                case "remarks":
                    asset.Remarks = value;
                    break;
                case "domain":
                    asset.Domain = value;
                    break;
                case "ostype":
                    asset.OSType = value;
                    break;
                case "os":
                    asset.OS = value;
                    break;
                case "fortiedr":
                    asset.FortiEDR = value;
                    break;
            }
        }

        private void UpdateAssetFromExcel(Asset existing, Asset newData, bool allFields)
        {
            if (allFields || !string.IsNullOrEmpty(newData.AssetName))
                existing.AssetName = newData.AssetName ?? existing.AssetName;

            if (allFields || !string.IsNullOrEmpty(newData.AssetTag))
                existing.AssetTag = newData.AssetTag ?? existing.AssetTag;

            if (allFields || !string.IsNullOrEmpty(newData.Type))
                existing.Type = newData.Type ?? existing.Type;

            if (allFields || !string.IsNullOrEmpty(newData.Model))
                existing.Model = newData.Model ?? existing.Model;

            if (allFields || !string.IsNullOrEmpty(newData.Manufacturer))
                existing.Manufacturer = newData.Manufacturer ?? existing.Manufacturer;

            if (allFields || !string.IsNullOrEmpty(newData.SerialNumber))
                existing.SerialNumber = newData.SerialNumber ?? existing.SerialNumber;

            if (allFields || !string.IsNullOrEmpty(newData.IPAddress))
                existing.IPAddress = newData.IPAddress ?? existing.IPAddress;

            if (allFields || !string.IsNullOrEmpty(newData.MACAddress))
                existing.MACAddress = newData.MACAddress ?? existing.MACAddress;

            if (allFields || !string.IsNullOrEmpty(newData.Area))
                existing.Area = newData.Area ?? existing.Area;

            if (allFields || !string.IsNullOrEmpty(newData.Location))
                existing.Location = newData.Location ?? existing.Location;

            if (allFields || (newData.PurchaseDate.HasValue && newData.PurchaseDate.Value > DateTime.MinValue))
                existing.PurchaseDate = newData.PurchaseDate ?? existing.PurchaseDate;

            if (allFields || (newData.WarrantyDate.HasValue && newData.WarrantyDate.Value > DateTime.MinValue))
                existing.WarrantyDate = newData.WarrantyDate ?? existing.WarrantyDate;

            if (allFields || !string.IsNullOrEmpty(newData.Remarks))
                existing.Remarks = newData.Remarks ?? existing.Remarks;

            if (allFields || !string.IsNullOrEmpty(newData.Domain))
                existing.Domain = newData.Domain ?? existing.Domain;

            if (allFields || !string.IsNullOrEmpty(newData.OSType))
                existing.OSType = newData.OSType ?? existing.OSType;

            if (allFields || !string.IsNullOrEmpty(newData.OS))
                existing.OS = newData.OS ?? existing.OS;

            if (allFields || !string.IsNullOrEmpty(newData.FortiEDR))
                existing.FortiEDR = newData.FortiEDR ?? existing.FortiEDR;
        }

        public class ImportStats
        {
            public int Total { get; set; }
            public int Added { get; set; }
            public int Updated { get; set; }
            public int Skipped { get; set; }
            public int Errors { get; set; }
        }
    }
}