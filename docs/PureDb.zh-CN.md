# PureDb 适配说明

`DbDialectKind.PureDb` 面向
[PureDb](https://github.com/donet-org-cn/PureDb)（纯 .NET 10 嵌入式数据库，
支持 SQL、KV、JSON、ADO.NET、事务与 `.dbx` 文件加密）。实测基线：
**`PureDb 1.1.0`**（net10.0），嵌入模式，进程内运行、零原生依赖。

> 平台约束：PureDb 包只有 `net10.0` 资产。FlyAotOrm 库本身仍是
> `net8.0`/`net10.0`/`net11.0` 多目标，但实际使用 PureDb 驱动的消费者
> 项目必须是 `net10.0`（`net8.0`/`net11.0` 项目没有可用的 PureDb 驱动包）。

## 连接

```csharp
using PureDb.AdoNet;

await using var connection = new PureDbConnection("Data Source=app");
await connection.OpenAsync();
var db = new FlyDb(connection, DbDialectKind.PureDb);

// 也可以经 DbProviderFactory 创建同一连接
```

原生库自动补 `.dbx` 后缀（如 `app.dbx`）；同目录同库多连接默认 `Shared`，
写事务串行提交。测试用临时目录文件库，用完删目录即可。

## 渲染形状

PureDb 的 SQL 子集与 SQLite 形状一致，真库逐条验证过（`PureDbLiveTests`）：
双引号标识符、限定星号（`"User".*`）、`@name` 参数（带 `@` 前缀或裸名均可，
FlyAotOrm 统一发 `@p0` 形式）、参数化 `LIMIT`/`OFFSET`、`EXISTS`、`BETWEEN`、
`CASE WHEN`、以及 `INSERT ... RETURNING` 全部原生支持。因此 `PureDbRenderer`
只做双引号，没有 NovaDb 那类兼容层；独立成类是为了以后分化时可检索。

## 类型映射（严格类型，无亲和性兜底）

| C# | PureDb 列类型 | 说明 |
| --- | --- | --- |
| `int` / `long` | `INTEGER` | 驱动映射 Int64 有符号 64 位；主键另见下 |
| `bool` | `INTEGER`（0/1） | 参数透传 bool、读出为 Int64，`FlyDbValueConverter` 双向转换 |
| `string` | `TEXT` | UTF-8；无长度约束，不要写 `varchar(n)` |
| `DateTime` | `TEXT` | 驱动写为 ISO 8601 文本，读出为字符串后由转换器解析 |
| `DateOnly`/`TimeOnly`/`DateTimeOffset` | `TEXT` | 转换器写 ISO `O` 文本；`DateTimeOffset` 亦然 |
| `Guid` | `TEXT` | 转换器写 `D` 格式文本 |
| `double` / `decimal` | `REAL` | ⚠️ Decimal 依驱动规则转为 Double，有精度损失，不要用于精确金额 |
| `byte[]` | `BLOB` | 直接映射 |
| 枚举 | `INTEGER` 或 `TEXT` | 由 `EnumStorage` 决定，名称存储存枚举名文本 |

## 主键铁律（引擎硬限制）

- 每表必须且只能有一个单列 `INTEGER PRIMARY KEY`，取值范围 `[0, 2^40)`。
- 省略主键或传 NULL 时，引擎按当前最大值加一分配（空表从 1 起），
  **不提供 `AUTOINCREMENT` 的永不复用保证**。FlyAotOrm 生成 CRUD 对
  identity 主键不插值，正好匹配该行为。
- 复合主键、字符串/Guid 主键、`AUTOINCREMENT` 关键字、`WITHOUT ROWID`
  均不支持。PureDb 只适合整数主键实体；assigned 主键必须是范围内的非负整数。

```sql
CREATE TABLE IF NOT EXISTS users (
    id INTEGER PRIMARY KEY,
    name TEXT NOT NULL,
    profile TEXT
);
```

## 查询、CRUD 与删除

生成 CRUD 已有 `PureDbXxxSql` 常量并接入各 `GetXxxSql(dialect)` 开关
（双引号）；`InsertReturningAsync` 通过原生 `RETURNING` 一次返回主键与全部列。
条件删除走 `DeleteAsync(SqlCondition)`，渲染为标准 `DELETE ... WHERE`，
与 SQLite 一致，同样以真实表名限定列。

FlyAotOrm 不做迁移，建表 DDL 手写。PureDb 不支持 `ALTER TABLE`、`PRAGMA`、
`ATTACH`、FTS、RTree；FlyAotOrm 也不生成这些语句。

## 已知限制

1. 驱动仅 `net10.0`：非 net10 消费者无法使用 PureDb 方言（渲染器与生成代码仍可用）。
2. Decimal 精度：底层是 REAL（double），写入即可能丢精度。
3. 主键值域 `[0, 2^40)`：大整数键、负数键、字符串/Guid 主键不适用。
4. `ALTER TABLE`/`PRAGMA` 等维护操作走 PureDb 的 C# API，不在 FlyAotOrm 范围内。

## AOT 说明

PureDb 是纯托管实现（核心与 SQLite 兼容包均以 .NET 10 为目标，运行时无需
原生库），并已在其仓库验证 Windows x64 / Linux x64 / Linux ARM64 NativeAOT。
`FlyDb` + 生成 CRUD/物化器路径保持 AOT 安全：固定 SQL 常量、显式参数、
生成物化器、ADO.NET 执行。
