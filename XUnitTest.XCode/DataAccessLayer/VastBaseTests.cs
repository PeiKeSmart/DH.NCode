using System;
using System.IO;
using System.Linq;
using NewLife;
using NewLife.Log;
using NewLife.UnitTest;
using XCode;
using XCode.DataAccessLayer;
using Xunit;

namespace XUnitTest.XCode.DataAccessLayer;

/// <summary>VastBase 数据库测试。VastBase 是基于 PostgreSQL 的国产数据库，使用 Npgsql 驱动</summary>
[TestCaseOrderer("NewLife.UnitTest.PriorityOrderer", "NewLife.UnitTest")]
public class VastBaseTests
{
    private static String _ConnStr = "Server=localhost;Port=5432;Database=test;Uid=postgres;Pwd=postgres;Search Path=public";

    public VastBaseTests()
    {
        var f = "Config\\vastbase.config".GetFullPath();
        if (File.Exists(f))
            _ConnStr = File.ReadAllText(f);
        else
            File.WriteAllText(f.EnsureDirectory(true), _ConnStr);
    }

    [TestOrder(0)]
    [Fact]
    public void InitTest()
    {
        var db = DbFactory.Create(DatabaseType.VastBase);
        Assert.NotNull(db);
        Assert.Equal(DatabaseType.VastBase, db.Type);

        XTrace.WriteLine("VastBase Provider Type: {0}", db.GetType().FullName);
    }

    [TestOrder(10)]
    [Fact(Skip = "需要 VastBase/PostgreSQL 数据库服务")]
    public void ConnectTest()
    {
        var db = DbFactory.Create(DatabaseType.VastBase);
        var factory = db.Factory;
        Assert.NotNull(factory);

        var conn = factory.CreateConnection();
        conn.ConnectionString = _ConnStr;
        conn.Open();

        Assert.Equal(System.Data.ConnectionState.Open, conn.State);
        conn.Close();
    }

    [TestOrder(20)]
    [Fact(DisplayName = "元数据测试", Skip = "需要 VastBase/PostgreSQL 数据库服务")]
    public void MetaDataTest()
    {
        var db = DbFactory.Create(DatabaseType.VastBase);
        var meta = db.CreateMetaData();
        Assert.NotNull(meta);
    }

    [TestOrder(30)]
    [Fact(DisplayName = "DatabaseType 验证")]
    public void DatabaseTypeTest()
    {
        var db = DbFactory.Create(DatabaseType.VastBase);
        Assert.NotNull(db);
        Assert.Equal(DatabaseType.VastBase, db.Type);

        // 验证注册的数据库类型正确
        var db2 = DbFactory.Create(DatabaseType.VastBase);
        Assert.Same(db.GetType(), db2.GetType());
    }

    [TestOrder(40)]
    [Fact(DisplayName = "分表索引名包含实际表名")]
    public void FixShardIndexName()
    {
        // PostgreSQL 系数据库的索引名在架构内唯一，分表若沿用基表索引名，第二张分表创建索引必然重名失败
        var db = DbFactory.Create(DatabaseType.VastBase);
        var table = new XTable("Log_202611") { Name = "Log" };
        var di = table.CreateIndex();
        di.Name = "IX_Log_CreateTime";
        di.Columns = ["CreateTime"];
        table.Indexes.Add(di);

        DAL.FixIndexName(db, table);

        Assert.Equal("IX_Log_202611_CreateTime", di.Name);

        // 幂等，已经包含实际表名时不再改动
        DAL.FixIndexName(db, table);

        Assert.Equal("IX_Log_202611_CreateTime", di.Name);

        // 生成的建索引语句使用分表表名，避免多张分表索引重名
        var md = (DbMetaData)db.CreateMetaData();
        var sql = md.CreateIndexSQL(di);
        Assert.Contains("Log_202611", sql!);

        // 相邻分表生成的索引名不同，同一架构内不会重名
        var table2 = new XTable("Log_202612") { Name = "Log" };
        var di2 = table2.CreateIndex();
        di2.Name = "IX_Log_CreateTime";
        di2.Columns = ["CreateTime"];
        table2.Indexes.Add(di2);

        DAL.FixIndexName(db, table2);

        Assert.Equal("IX_Log_202612_CreateTime", di2.Name);
        Assert.NotEqual(di.Name, di2.Name);

        // 索引名在表范围内唯一的数据库（如 SQLite）保持既有索引名不变
        var db2 = DbFactory.Create(DatabaseType.SQLite);
        var table3 = new XTable("Log_202611") { Name = "Log" };
        var di3 = table3.CreateIndex();
        di3.Name = "IX_Log_CreateTime";
        di3.Columns = ["CreateTime"];
        table3.Indexes.Add(di3);

        DAL.FixIndexName(db2, table3);

        Assert.Equal("IX_Log_CreateTime", di3.Name);
    }
}
