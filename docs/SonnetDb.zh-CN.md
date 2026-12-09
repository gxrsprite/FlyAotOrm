# SonnetDb 适配说明

`DbDialectKind.SonnetDb` 面向
[SonnetDB](https://github.com/IoTSharp/SonnetDB) 的**关系表**模型，经其 ADO.NET
驱动 `SonnetDB.Data.SndbConnection` 访问（嵌入进程内目录或远程 Server 同一套 API）。
实测基线：**`SonnetDB 5.2.0`**（嵌入模式，net10.0/net11.0 资产）。

> 驱动目标框架：SonnetDB 包只有 `net10.0`/`net11.0` 资产，没有 `net8.0`。
> FlyAotOrm 库本身仍是 `net8.0`/`net10.0`/`net11.0` 多目标，但实际使用
> SonnetDb 方言的消费者项目必须是 net10.0 或 net11.0。

## 连接

```csharp
using SonnetDB.Data;

await using var connection = new SndbConnection("Data Source=./demo-data");
await connection.OpenAsync();
var db = new FlyDb(connection, DbDialectKind.SonnetDb);

await UserCrud.InsertAsync(connection, user, DbDialectKind.SonnetDb);
var inserted = await UserCrud.InsertReturningAsync(connection, user, DbDialectKind.SonnetDb);
```

远程模式只需把连接串换成 `sonnetdb+http://host:5080/db;Token=...`，同一套 API。

## 渲染分化点（`SonnetDbRenderer`，逐条真库验证）

| 形状 | SonnetDB 行为 | 本仓做法 |
| --- | --- | --- |
| 限定星号 `"User".*` | ❌ 解析报错（`.` 后期望列名） | 一律裸 `*` |
| `RETURNING "id" AS "Id"` | ❌ 别名不支持（语句末尾多余内容） | RETURNING 只列列名、不带别名（物化器按序号读） |
| 内联 `flag = 1` | ❌ `无法比较 Boolean 与 Int64` | 内联 bool 渲染为 `TRUE`/`FALSE`；参数化 bool 走原生 BOOL 绑定 |

其余与 SQLite 形状一致并已真库验证：双引号标识符、`@name` 参数
（带 `@` 前缀或裸名均可，FlyAotOrm 统一发 `@p0`）、参数化 `LIMIT`/`OFFSET`、
`EXISTS`、`BETWEEN`、投影别名、标准 `DELETE`/`UPDATE`。
条件删除走 `DeleteAsync(SqlCondition)`，同样以真实表名限定列。

## 类型映射（严格类型）

关系表支持 `INT`、`FLOAT`、`DECIMAL(p,s)`、`BOOL`、`STRING`、`DATETIME`、
`DATETIME2`、`DATETIMEOFFSET`、`TIME`、`DURATION`、`BLOB`、`JSON`：

| C# | SonnetDB 列 | 说明 |
| --- | --- | --- |
| `int` / `long` | `INT` | Int64 语义 |
| `bool` | `BOOL` | 原生布尔，参数与内联均可（内联见上） |
| `string` | `STRING` | 无长度参数，不要写 `varchar(n)` |
| `DateTime` | `DATETIME2`（推荐） | 按 UTC ticks 保存、保留完整精度；`DATETIME` 是毫秒布局，亚毫秒值会被拒绝 |
| `DateTimeOffset` | `DATETIMEOFFSET` | UTC ticks、零偏移返回 |
| `DateOnly` / `TimeOnly` | `STRING` | 转换器写 ISO `O` 文本；SonnetDB 的原生 `TIME` 列只接受带日期/时区的值才能转 TimeOnly，跟 FlyAotOrm 的文本通道不一致，故统一走 STRING |
| `Guid` | `STRING` | 转换器写 `D` 格式文本 |
| `double` / `decimal` | `FLOAT` / `DECIMAL(p,s)` | Decimal 精确持久化（16 字节 payload）；注意 `SUM(INT)` 溢出行为与 Float 不同 |
| `byte[]` | `BLOB` | 直接映射 |
| 枚举 | `INT` 或 `STRING` | 由 `EnumStorage` 决定 |

## 主键与自增

- 表级声明 `PRIMARY KEY (id)` 或列级声明均可，主键列会被强制 NOT NULL。
- 每表最多一个 `INT AUTO_INCREMENT` 列（兼容拼写 `AUTOINCREMENT`、`IDENTITY`）：
  INSERT 省略/写 NULL/DEFAULT 时从 1 起单调分配，显式整数写入会推进高水位；
  已分配值即使回滚也不复用，`DELETE` 不重置序列。
- FlyAotOrm 生成 CRUD 对 identity 主键不插值，正好匹配该行为；
  assigned 主键直接写显式整数即可。
- `INSERT` 必须带列清单：`INSERT INTO t VALUES (...)`（无列名）不被接受，
  生成 SQL 本来就带列清单，种子手写 SQL 时注意。

```sql
CREATE TABLE "users" (
    "id" INT AUTO_INCREMENT,
    "name" STRING NOT NULL,
    "created_at" DATETIME2 NOT NULL,
    PRIMARY KEY ("id")
);
```

## 查询、CRUD 与限制

生成 CRUD 已有 `SonnetDbXxxSql` 常量并接入各 `GetXxxSql(dialect)` 开关
（双引号）。`InsertReturningAsync` 通过原生 `RETURNING`（无别名列清单）
一次返回自增后主键与全部列。

SonnetDB 关系表不支持 `ALTER TABLE` 的部分旧形态已补齐（新增/改型/改名列与改表名），
`PRAGMA`/`ATTACH`/FTS/RTree 仍不在 SQL 面内；FlyAotOrm 不生成这些语句，
维护操作走 SonnetDB 的 C# API。单语句文本不接受多语句批处理（一起提交走
`ExecuteTransactionAsync` 或显式事务），手写种子 SQL 请逐条执行。

## 测试说明

`SonnetDbLiveTests` 在 net10.0/net11.0 条件编译运行，使用临时目录嵌入库
（每用例独立目录、精确双引号标识符 DDL），覆盖 Query DSL、生成 CRUD、
RETURNING、条件/主键删除与 Repository 删除。FlyAotOrm 不做迁移，建表 DDL 手写。

## AOT 说明

SonnetDB 核心为纯托管 .NET 实现，ADO.NET 包提供 net10.0/net11.0 目标；
`FlyDb` + 生成 CRUD/物化器路径保持 AOT 安全：固定 SQL 常量、显式参数、
生成物化器、ADO.NET 执行。
