namespace TryLog.Migrations
{
    using System;
    using System.Data.Entity.Migrations;
    
    /// <summary>
    /// 加上「沿用到哪天」和封存期間，並補上現在封存中的目標。
    /// 以前封存過、已經恢復的查不到，不補。
    /// </summary>
    public partial class AddAdoptedUntilAndArchivePeriods : DbMigration
    {
        public override void Up()
        {
            CreateTable(
                "dbo.GoalArchivePeriods",
                c => new
                    {
                        Id = c.Int(nullable: false, identity: true),
                        GoalId = c.Int(nullable: false),
                        ArchivedOn = c.DateTime(nullable: false, storeType: "date"),
                        RestoredOn = c.DateTime(storeType: "date"),
                    })
                .PrimaryKey(t => t.Id)
                .ForeignKey("dbo.Goals", t => t.GoalId, cascadeDelete: true)
                .Index(t => t.GoalId);
            
            AddColumn("dbo.Attempts", "AdoptedUntil", c => c.DateTime(storeType: "date"));

            // 封存中的目標各補一筆。ArchivedAt 是 UTC，要換成使用者那邊的日期；換過時區的，生效後用新時區（跟 TimeZoneHelper.GetLocalNow 一樣）
            Sql(@"
INSERT INTO dbo.GoalArchivePeriods (GoalId, ArchivedOn)
SELECT g.Id,
    CASE WHEN u.PendingTimeZone IS NOT NULL AND CAST(t.LocalAt AS date) >= u.TimeZoneEffectiveDate
        THEN CAST(g.ArchivedAt AT TIME ZONE 'UTC' AT TIME ZONE u.PendingTimeZone AS date)
        ELSE CAST(t.LocalAt AS date) END
FROM dbo.Goals g
JOIN dbo.Users u ON u.Id = g.UserId
CROSS APPLY (SELECT g.ArchivedAt AT TIME ZONE 'UTC' AT TIME ZONE u.TimeZone AS LocalAt) t
WHERE g.ArchivedAt IS NOT NULL");

            // 封存時還在沿用的方法（最後一個方法，而且評估有用），沿用到封存前一天
            // 包在 EXEC 裡：產生成一份 SQL 腳本來跑時，同一批剛加的欄位直接用會說找不到
            Sql(@"EXEC(N'
UPDATE a SET AdoptedUntil = DATEADD(day, -1, p.ArchivedOn)
FROM dbo.GoalArchivePeriods p
CROSS APPLY (SELECT TOP 1 x.Id FROM dbo.Attempts x WHERE x.GoalId = p.GoalId ORDER BY x.StartDate DESC, x.AttemptNo DESC) l
JOIN dbo.Attempts a ON a.Id = l.Id
WHERE p.RestoredOn IS NULL AND a.Result = 1')");
        }
        
        public override void Down()
        {
            DropForeignKey("dbo.GoalArchivePeriods", "GoalId", "dbo.Goals");
            DropIndex("dbo.GoalArchivePeriods", new[] { "GoalId" });
            DropColumn("dbo.Attempts", "AdoptedUntil");
            DropTable("dbo.GoalArchivePeriods");
        }
    }
}
