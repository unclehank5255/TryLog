namespace TryLog.Migrations
{
    using System;
    using System.Data.Entity.Migrations;
    
    public partial class AddAttemptCompletion : DbMigration
    {
        public override void Up()
        {
            AddColumn("dbo.Attempts", "DoneCount", c => c.Int());
            AddColumn("dbo.Attempts", "TargetCount", c => c.Int());
            AddColumn("dbo.Attempts", "RecordedDayCount", c => c.Int());
        }
        
        public override void Down()
        {
            DropColumn("dbo.Attempts", "RecordedDayCount");
            DropColumn("dbo.Attempts", "TargetCount");
            DropColumn("dbo.Attempts", "DoneCount");
        }
    }
}
