namespace TryLog.Migrations
{
    using System;
    using System.Data.Entity.Migrations;
    
    public partial class AddAttemptIsEarlyEvaluated : DbMigration
    {
        public override void Up()
        {
            AddColumn("dbo.Attempts", "IsEarlyEvaluated", c => c.Boolean(nullable: false, defaultValue: false));   // 舊資料全部 false
        }
        
        public override void Down()
        {
            DropColumn("dbo.Attempts", "IsEarlyEvaluated");
        }
    }
}
