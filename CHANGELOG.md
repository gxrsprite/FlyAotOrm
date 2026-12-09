# 更新记录

## 1.2.0

- 新增条件删除：`{Entity}Crud.DeleteAsync(DbConnection, SqlCondition, DbDialectKind, ...)` 与 Repository 的 `DeleteAsync(SqlCondition)` / `DeleteAsync(TKey)`，复用 Query DSL 条件 AST，返回受影响行数；渲染时以真实表名限定列（DELETE 不支持 SELECT 别名）。新增 `DORM014` 诊断与真库测试。
- 新增 PureDb 方言（`DbDialectKind.PureDb` + `PureDbRenderer` + 生成 CRUD 常量）：纯 .NET 10 嵌入式引擎的 ADO.NET 驱动接入，原生 `RETURNING` 支持 InsertReturning；驱动仅 net10.0，Live 测试按条件编译在 net10.0 运行，见 [PureDb 适配说明](docs/PureDb.zh-CN.md)。
- 新增 SonnetDb 方言（`DbDialectKind.SonnetDb` + `SonnetDbRenderer` + 生成 CRUD 常量）：关系表经 `SndbConnection` 嵌入/远程双模接入，RETURNING 无别名列清单、裸 `*`、内联 bool 用 TRUE/FALSE；驱动仅 net10.0/net11.0，Live 测试按条件编译在两目标运行，见 [SonnetDb 适配说明](docs/SonnetDb.zh-CN.md)。

## 1.1.0

- 库原生多目标 `net8.0` / `net10.0` / `net11.0`；生成器保持 `netstandard2.0`。三 TFM 均通过全量测试。
- SQL Server 生成 CRUD 的 `InsertReturningAsync` 改用 `OUTPUT INSERTED`，一次往返返回主键与全部列；新增 `SqlServerLiveTests`（按 TFM 隔离库 `flyaotorm_test_net8/net10/net11`，覆盖 CRUD、identity/assigned `OUTPUT INSERTED`、保留字标识符、Query DSL 分页/Join 投影、`Guid`/`DateOnly`/`TimeOnly`/`DateTimeOffset` 与枚举存储）与 [SQL Server 适配说明](docs/SqlServer.zh-CN.md)；本地以 Microsoft SQL Server 2025 (RTM) + `Microsoft.Data.SqlClient 7.0.2` 三 TFM 实测通过。
- MySQL 补齐真库测试与 `InsertReturningAsync`（多语句 INSERT + `LAST_INSERT_ID()`，identity/assigned 主键均覆盖），新增 [MySQL 适配说明](docs/MySql.zh-CN.md)；本地以 MySQL 8.4.9 + MySqlConnector 2.6.2 实测通过。

## 1.0.0

- 枚举列支持 `DbEnumStorage.Number`（默认）和 `DbEnumStorage.String`，覆盖生成 CRUD、查询条件与内联参数。
- 枚举读取兼容数字、名称、数字字符串和可空值；NativeAOT 示例增加两种存储方式的读写验证。
- NovaDb 方言适配到 `NewLife.NovaDb 1.0.2026.1121-beta0244`（索引/LIMIT 下推、反斜杠字面量转义）。

首个正式版本，面向数据库访问相对直接、需要 NativeAOT 的工具类和小型应用。已发布到 nuget.org：`FlyAotOrm.Abstractions`、`FlyAotOrm.Core`、`FlyAotOrm.Generator` 1.0.0。

- 提供生成的实体/DTO 映射、固定 CRUD、typed Query DSL、Repository 和默认查询过滤器。
- 提供 SQLite、PostgreSQL、MySQL、SQL Server 和 NovaDb 方言渲染。
- 生成器以 Roslyn 4.8 为基线；包消费验证使用 .NET SDK 8.0.425。
- 本地验证：102 项测试通过，3 项外部数据库测试因未配置连接而明确跳过；Release 打包、纯 NuGet 安装执行和 win-x64 NativeAOT 编译运行通过。
- 外部测试连接改用 `FLYAOTORM_TEST_POSTGRES` / `FLYAOTORM_TEST_SQLSERVER` 环境变量，配置后连接或执行失败会使测试失败。必须使用专用、可清理的测试数据库。

### 边界

不提供 LINQ Provider、迁移、变更跟踪、导航属性或懒加载。方言 SQL 渲染覆盖不等同于所有数据库驱动的真实执行与 NativeAOT 验证；本次包消费与 AOT 冒烟使用 SQLite。安装包与源码受 MIT 许可。
