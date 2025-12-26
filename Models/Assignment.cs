using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Inventory_Management.Models
{
    [Table("ASSIGNMENT")]
    public class Assignment
    {
        public int AssetID { get; set; }
        public int EmployeeID { get; set; }
        public int? AdminID { get; set; }

        [MaxLength(50)]
        public string? Status { get; set; }

        [ForeignKey(nameof(AssetID))]
        public Asset? Asset { get; set; }

        [ForeignKey(nameof(EmployeeID))]
        public Employee? Employee { get; set; }

        [ForeignKey(nameof(AdminID))]
        public Admin? Admin { get; set; }

        // Add these tracking fields
        public DateTime? LastUpdated { get; set; }
        public string? UpdatedBy { get; set; }
    }
}