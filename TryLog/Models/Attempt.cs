using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace TryLog.Models
{
    public class Attempt
    {
        [Key]
        [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
        public int Id { get; set; }

        [Index("IX_Goal_AttemptNo", 1, IsUnique = true)]
        public int GoalId { get; set; }

        [Index("IX_Goal_AttemptNo", 2, IsUnique = true)]
        public int AttemptNo { get; set; }

        [Required]
        [StringLength(30)]
        public string Content { get; set; }

        [Column(TypeName = "date")]
        public DateTime StartDate { get; set; }

        [Column(TypeName = "date")]
        public DateTime EndDate { get; set; }

        [StringLength(200)]
        public string Plus { get; set; }

        [StringLength(200)]
        public string Minus { get; set; }

        public AttemptResult? Result { get; set; }

        [Column(TypeName = "datetime2")]
        public DateTime? EvaluatedAt { get; set; }
        public int? DoneCount { get; set; }          // 做到幾天（每週有上限）
        public int? TargetCount { get; set; }        // 應該做到幾天
        public int? RecordedDayCount { get; set; }   // 記錄了幾天

        [NotMapped]
        public int? Percent
        {
            get
            {
                if (TargetCount == null || TargetCount == 0 || DoneCount == null)
                {
                    return null;
                }
                return DoneCount.Value * 100 / TargetCount.Value;
            }
        }
        [ForeignKey("GoalId")]
        public virtual Goal Goal { get; set; }
        // 提前評估：方法還在進行中就評估有用／沒用。Log 用它標「參考就好」
        public bool IsEarlyEvaluated { get; set; }

        // 沿用到哪天（含當天）；null 代表還在沿用。只有「有用」的方法會填
        [Column(TypeName = "date")]
        public DateTime? AdoptedUntil { get; set; }
    }
}
