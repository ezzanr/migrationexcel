using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Inventory_Management.Models
{
    [Table("EMPLOYEE")]
    public class Employee
    {
        [Key]
        public int EmployeeID { get; set; }

        [MaxLength(100)]
        public string? EmployeeName { get; set; }

        public ICollection<Assignment>? Assignments { get; set; }

        // Add these tracking fields
        public DateTime? LastUpdated { get; set; }
        public string? UpdatedBy { get; set; }
    }
}