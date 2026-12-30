using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace TryLog.Models
{
    /// <summary>
    /// 一次封存的期間。ArchivedOn 當天照常算，隔天到 RestoredOn 前一天不算。
    /// Goal.ArchivedAt 恢復時會清空，而且可能封存好幾次，所以要另外記。
    /// </summary>
    public class GoalArchivePeriod
    {
        [Key]
        [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
        public int Id { get; set; }

        public int GoalId { get; set; }

        // 使用者時區的日期
        [Column(TypeName = "date")]
        public DateTime ArchivedOn { get; set; }

        // 使用者時區的日期；null 代表還在封存
        [Column(TypeName = "date")]
        public DateTime? RestoredOn { get; set; }

        [ForeignKey("GoalId")]
        public virtual Goal Goal { get; set; }
    }
}
