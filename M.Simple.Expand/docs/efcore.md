# M.Simple.EntityFrameworkCore

.NET 8 / EF Core 8 基础数据访问包，当前核心包版本为 `1.0.1.1`。提供单主键及联合主键实体仓储、工作单元、条件查询、DTO 分页和 EF 原生条件更新/删除。

1.0.0.7 包含不兼容 API 变更：仅保留单泛型仓储，移除实体基类及接口，工作单元改名为 ISimpleUnitOfWork。升级前请按下方迁移说明调整调用方。

## 自定义仓储：组合基础仓储

SimpleBasicRepository<TEntity> 为 sealed，不开放继承或方法重写。业务仓储注入基础接口复用 CRUD，业务接口只声明业务方法，不继承基础仓储接口：

```csharp
public interface IAcademicApplyRepository
{
    Task<AcademicApplyEntity?> GetAcademicApplyByIdAsync(int id, CancellationToken token);
}

public sealed class AcademicApplyRepository(
    ISimpleBasicRepository<AcademicApplyEntity> repository) : IAcademicApplyRepository
{
    public Task<AcademicApplyEntity?> GetAcademicApplyByIdAsync(int id, CancellationToken token)
        => repository.FindAsync(x => x.ApplyId == id, cancellationToken: token);
}
```

注册 DbContext 和 AddSimpleEfCore 后，注册业务仓储。仅需通用 CRUD 的业务服务可直接注入 ISimpleBasicRepository<TEntity> 等基础接口；保存与事务仍通过同一作用域的 ISimpleUnitOfWork 完成。

通过程序集扫描注册业务仓储时，业务接口不要继承基础仓储接口，否则业务仓储可能被注册为其自身构造函数所需的基础接口，造成循环依赖。已有继承实现需要迁移为上述组合方式；此变更不兼容原有派生类。

## 仓储接口迁移

当前源码仅保留 `ISimpleBasicRepository<TEntity>`，单主键和联合主键使用同一接口。此改动不兼容旧的双泛型接口，升级时请同步迁移：

| 旧 API | 当前 API |
|---|---|
| IUnitOfWork | ISimpleUnitOfWork |
| ISimpleBasicRepository<TEntity, TKey> | ISimpleBasicRepository<TEntity> |
| GetByKeyAsync(id) | FindAsync(x => x.Id == id) |
| RemoveByIdAsync(id) | FindAsync 查询后 Remove，或使用立即执行的 ExecuteDeleteAsync |
| FirstOrDefaultAsync(predicate) | FindAsync(predicate) |
| ListAsync(predicate) | FindListAsync(predicate) |

FindAsync 未找到时返回 null。AddSimpleEfCore 自动注册单泛型仓储和 ISimpleUnitOfWork，生命周期均为 Scoped，同一作用域共用 DbContext。

## 联合主键

不带 TKey 的接口提供通用 CRUD，通过条件表达式定位记录。EF 可使用 HasKey 或 [PrimaryKey] 配置联合主键：

```csharp
modelBuilder.Entity<OrderDetail>()
    .HasKey(x => new { x.OrderId, x.ProductId });

// 构造函数注入 ISimpleBasicRepository<OrderDetail> repository 和 ISimpleUnitOfWork unitOfWork
var detail = await repository.FindAsync(
    x => x.OrderId == orderId && x.ProductId == productId,
    tracking: true, cancellationToken: token);

if (detail is not null)
{
    repository.Remove(detail);
    await unitOfWork.SaveChangesAsync(token);
}
```

通用接口不提供 GetByKeyAsync 或 RemoveByIdAsync。Update、UpdateProperties、Remove 和 RemoveRange 会按全部主键字段匹配已跟踪实体，并使用 EF 的主键值比较器。单主键同样通过条件查询定位记录。实现类为 sealed，不供业务继承。

## 安装与注册

安装 M.Simple.EntityFrameworkCore，并按数据库选择 EF 官方或第三方提供程序。数据库连接、服务器版本和重试策略由应用配置。

```csharp
using M.Simple.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

// 例如安装 Microsoft.EntityFrameworkCore.SqlServer 后：
services.AddDbContext<AppDbContext>(options => options.UseSqlServer(connectionString));
services.AddSimpleEfCore<AppDbContext>();
```

MySQL 同样先使用对应提供程序的 UseMySql 配置 DbContext，再调用 AddSimpleEfCore。仅允许一个默认上下文，仓储和工作单元均为 Scoped。

### 完整连接配置示例

下面使用 SQL Server；在使用方项目目录安装：

```powershell
dotnet add package M.Simple.EntityFrameworkCore --version 1.0.1.1
dotnet add package Microsoft.EntityFrameworkCore.SqlServer --version 8.0.22
```

appsettings.json：

```json
{
  "ConnectionStrings": {
    "Business": "Server=localhost;Database=MyBusiness;Integrated Security=true;TrustServerCertificate=true"
  }
}
```

Program.cs：

```csharp
using M.Simple.EntityFrameworkCore; // 本次新增：仓储与工作单元注册。
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddControllers();
// 本次新增：从 ConnectionStrings:Business 读取连接，注册同作用域的上下文与仓储。
var connection = builder.Configuration.GetConnectionString("Business")
    ?? throw new InvalidOperationException("缺少 ConnectionStrings:Business");
builder.Services.AddSimpleEfCore<AppDbContext>(options => options.UseSqlServer(connection));

var app = builder.Build();
app.MapControllers();
app.Run();

public sealed class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<Product> Products => Set<Product>();
}

public sealed class Product
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public decimal Price { get; set; }
    public bool Enabled { get; set; } = true;
}
```

数据库表通过应用自身的 EF 迁移创建；服务注册不会自动建库建表。MySQL 项目改装 Pomelo.EntityFrameworkCore.MySql 8.x，将连接串改为 MySQL 格式，注册改为下面的 UseMySql 示例。两种提供程序按实际数据库选择一种。

### 合并注册与可选 SQL 日志（1.0.0.8）

```csharp
builder.Services.AddSimpleEfCore<DbServer>(
    options => options.UseMySql(mysqlConnection,
        new MySqlServerVersion(new Version(8, 0, 46))),
    sqlLogging =>
    {
        sqlLogging.SlowCommandThreshold = TimeSpan.FromSeconds(1);
        sqlLogging.LogParameterValues = false;
    });
```

一次注册 DbContext、仓储、ISimpleUnitOfWork，并为该上下文挂载 SQL 拦截器。省略第二个回调时不启用 SQL 日志；传入 `sqlLogging => { }` 使用默认日志配置。原来的无参注册仍支持已单独注册 DbContext 的场景。

日志使用 `ILogger<SimpleSqlLoggingInterceptor>`，普通成功和取消为 Information，慢命令为 Warning，失败为 Error。应用的日志级别过滤仍然生效：例如 M.Simple.Logging 的 MinimumLevel 为 Error 时不会保存正常查询日志。记录 SQL、参数名称/类型/大小、命令 ID、TraceId、上下文类型、数据库名称和命令耗时。Reader 耗时不包含读取及映射全部结果的时间；重试时每次命令尝试分别记录。InsertInBatchesAsync 直接执行 DbCommand，不进入该拦截器。

默认不记录参数值；开启 LogParameterValues 必须提供 ParameterValueFormatter 脱敏函数。默认 SQL 最多 16000 字符、参数 JSON 最多 8000 字符，可配置 MaxSqlLength / MaxParametersLength。日志或格式化异常不会改变数据库执行结果。SQL 中直接写入的字面量不会自动脱敏，业务应使用参数化查询。

如需手动挂载，可使用 AddSimpleEfSqlLogging 注册服务，再通过 options.AddInterceptors 添加 SimpleSqlLoggingInterceptor；不要对同一个上下文重复挂载。若 EF 自带 Microsoft.EntityFrameworkCore.Database.Command 分类也已输出，可能出现重复日志，可按分类过滤。日志数据库不要使用同一个被拦截的上下文同步写入，以免递归。

## 基础 CRUD

通过构造函数注入 `ISimpleBasicRepository<Product>` 与 `ISimpleUnitOfWork`：

```csharp
var product = new Product { Name = "示例商品", Price = 10 };
products.Add(product);
await unitOfWork.SaveChangesAsync(token); // 此时写入数据库并回填普通新增的主键

var item = await products.FindAsync(p => p.Id == product.Id); // 默认不跟踪，未找到返回 null
var exists = await products.AnyAsync(p => p.Name == "示例商品", token);
var count = await products.CountAsync(cancellationToken: token);
var list = await products.FindListAsync(p => p.Price > 0, token);

var tracked = await products.FindAsync(p => p.Id == product.Id, tracking: true,
    cancellationToken: token);
if (tracked is not null)
{
    tracked.Price = 20;
    await unitOfWork.SaveChangesAsync(token);
}

// 无需查询时，可指定更新字段；主键、生成字段和并发令牌禁止在此更新。
products.UpdateProperties(new Product { Id = product.Id, Price = 30 }, p => p.Price);
await unitOfWork.SaveChangesAsync(token);

var toRemove = await products.FindAsync(p => p.Id == product.Id,
    tracking: true, cancellationToken: token);
if (toRemove is not null)
{
    products.Remove(toRemove);
    await unitOfWork.SaveChangesAsync(token);
}
```

`AddRange` / `RemoveRange` 用于多个实体，仍通过 EF 跟踪和保存，并非原生批量 SQL。`Remove` 和 `RemoveRange` 均为物理删除。多仓储修改通过同一个 `ISimpleUnitOfWork` 一次保存。

新增操作也提供 `AddAsync(entity, token)`、`AddRangeAsync(entities, token)`，支持需要异步访问数据库的值生成器。它们仍只添加跟踪状态，不立即保存，必须调用 `SaveChangesAsync(token)` 才会插入数据。普通自增主键通常使用同步 `Add` 即可。`Update`、`UpdateRange`、`UpdateProperties`、`Remove`、`RemoveRange` 只修改内存跟踪状态，保留同步 API；数据库写入由异步保存完成，不使用 `Task.Run` 包装。

```csharp
await products.AddAsync(product, token);
await unitOfWork.SaveChangesAsync(token);
```

已移除 IEntity<TKey> 接口和 Entity<TKey> 基类，实体自行声明主键属性，无需继承或实现公共实体类型。仓储从 EF 模型读取主键，支持 [Key] 标注或 Fluent API 的 HasKey 配置；属性名和数据库列名可以自行定义。名为 Id 的属性可由 EF 按约定识别为主键。原先继承 Entity<TKey> 的实体需要移除继承并自行声明主键属性；直接实现 IEntity<TKey> 或使用其泛型约束的调用方需要同步移除引用。

```csharp
public class AcademicApplyEntity
{
    [System.ComponentModel.DataAnnotations.Key]
    [System.ComponentModel.DataAnnotations.Schema.Column("id")]
    [System.ComponentModel.DataAnnotations.Schema.DatabaseGenerated(
        System.ComponentModel.DataAnnotations.Schema.DatabaseGeneratedOption.Identity)]
    public int ApplyId { get; set; }
}

// 或通过 Fluent API 配置：
// modelBuilder.Entity<AcademicApplyEntity>().HasKey(x => x.ApplyId);
ISimpleBasicRepository<AcademicApplyEntity> repository;
var entity = await repository.FindAsync(x => x.ApplyId == id, cancellationToken: token);
```

通用仓储 ISimpleBasicRepository<TEntity> 支持单主键和联合主键，创建时要求实体已映射且具有主键。无主键实体不受支持。查询默认不跟踪，遵守全局查询过滤器。更新和删除通过映射主键匹配已跟踪实体，并排除临时主键。字符串、Guid、整数主键的生成规则由 EF 模型决定。

`UpdateProperties` 会复用同主键的已跟踪实体，并仅复制指定字段。上下文中其他已有修改仍会随保存提交，不会被清除。对带并发令牌的实体，优先查询跟踪实体后修改，以保留正确的原始令牌；扩展包不隐藏并发冲突或数据库异常。

## 工作单元事务

新增 BeginTransactionAsync、CommitTransactionAsync、RollbackTransactionAsync、SaveChangesAndCommitAsync，适用于 SQL Server / MySQL 关系型上下文。从 1.0.0.2 起提供这些 API。

```csharp
await unitOfWork.BeginTransactionAsync(token);
try
{
    // 通过 AOP 接口代理调用时，会等待前置、业务、后置全部完成。
    await service.SayHolle(msg, token);

    int affected = await unitOfWork.SaveChangesAndCommitAsync(token);
}
catch (Exception original)
{
    try { await unitOfWork.RollbackTransactionAsync(CancellationToken.None); }
    catch (Exception rollback) { original.Data["RollbackException"] = rollback; }
    throw;
}
```

| 方法 | 行为 |
|---|---|
| BeginTransactionAsync | 开启工作单元拥有的事务，不支持重复开启或嵌套 |
| SaveChangesAsync | 保存当前修改；不提交已有事务，无显式事务时保留 EF 原有默认行为 |
| CommitTransactionAsync | 提交工作单元事务，不自动保存尚未保存的修改 |
| RollbackTransactionAsync | 成功回滚工作单元事务后，自动清空 ChangeTracker，放弃所有尚未保存的修改 |
| SaveChangesAndCommitAsync | 先校验已开启工作单元事务，再保存并提交；返回本次 SaveChanges 的影响条目数，不包含此前保存的条目 |

没有 Begin 时，后三个事务结束方法均抛 InvalidOperationException，提示“请先调用 BeginTransactionAsync 开启事务。”。SaveChangesAndCommitAsync 会在任何写入前进行此检查。

需要中途取得自增 ID 或查询中间结果时，可以在同一事务内多次 SaveChangesAsync，再通过 CommitTransactionAsync 一起提交；任一阶段失败可全部回滚：

```csharp
await unitOfWork.BeginTransactionAsync(token);
try
{
    products.Add(new Product { Name = "阶段一", Price = 10 });
    await unitOfWork.SaveChangesAsync(token);
    products.Add(new Product { Name = "阶段二", Price = 20 });
    await unitOfWork.SaveChangesAsync(token);
    await unitOfWork.CommitTransactionAsync(token);
}
catch (Exception original)
{
    try { await unitOfWork.RollbackTransactionAsync(CancellationToken.None); }
    catch (Exception rollback) { original.Data["RollbackException"] = rollback; }
    throw;
}
```

事务边界与限制：

- 工作单元、仓储和前后置方法必须使用同一 Scoped DbContext。事务包含数据库操作，不自动覆盖邮件、HTTP、Redis 等外部副作用。
- 事务保存或提交失败（包括取消）后，后续保存/提交会被拒绝，必须显式回滚或结束作用域；SaveChangesAndCommitAsync 不自动回滚。业务自身抛错但未调用保存时，仍需调用方按约定回滚，不能吞掉异常后提交。
- 成功提交或回滚后释放事务，可再开启新事务；事务结束方法没有活动事务时不会静默成功。Commit 发生网络错误时实际提交结果可能不确定，不应自动重试。
- 只管理由本工作单元 Begin 创建的事务。遇到 DbContext 外部事务或环境事务时拒绝 Begin，不接管、不提交或回滚外部事务；普通 SaveChangesAsync 仍可参与外部事务，由其所有者管理。
- 工作单元实现 IDisposable/IAsyncDisposable，由 DI 在作用域结束时释放未结束事务（关系型提供程序通常回滚未提交事务），从不自动提交，也不释放由 DI 单独管理的 DbContext。
- 成功回滚后自动调用 `ChangeTracker.Clear()`，分离当前 DbContext 的全部实体，包括事务前已跟踪的实体和未保存的新增、修改、删除，无需业务再次调用。不会还原实体对象的属性或主键；继续操作应重新查询并跟踪实体。回滚失败时不清理跟踪，修复后可再次回滚；释放工作单元及外部直接回滚不触发此清理。此行为从 1.0.0.3 起提供。
- 不支持跨线程并行操作；不要在工作单元之外直接提交、替换或释放它拥有的事务。对这类事务归属变化会在保存/提交前检查并报错。
- 不自动启用重试。配置提供程序重试策略时，事务与执行策略的组合仍由调用方负责；不要无条件重放含外部副作用的业务。
- 提交成功后的事务释放也可能抛异常，此时不能视为业务尚未提交；不能据此盲目重试业务。
- ISimpleUnitOfWork 新增接口成员，自定义实现者升级源码时也需实现这些成员。

## 查询与分页

```csharp
var page = await products.Query()
    .WhereIf(!string.IsNullOrWhiteSpace(keyword), p => p.Name.Contains(keyword!))
    .OrderBy(p => p.Id)
    .Select(p => new { p.Id, p.Name })
    .ToPageAsync(pageNumber: 1, pageSize: 20, cancellationToken: token);
```

返回 `Items`、`TotalCount`、`PageNumber`、`PageSize`、`TotalPages`。页码从 1 开始，默认每页 20 条，最大 200 条，非法参数抛错。可给 `ToPageAsync` 传入 `options: new SimpleEfCoreOptions { MaxPageSize = 500 }`；这是单次调用选项，不是隐式的 DI 全局设置。

调用方必须显式排序，并包含唯一键作为同值排序的次序。总数和数据顺序执行两次查询，遇到并发写入时不保证快照一致，需要时自行配置事务隔离级别。关联、分组等查询继续使用原生 LINQ；`Query(true)` 开启跟踪。

## 范围筛选、OR 条件和分批读取

```csharp
decimal? minPrice = 10m;
decimal? maxPrice = null;
var query = products.Query()
    .WhereBetween(p => p.Price, minPrice, maxPrice)
    .WhereAny(p => p.Name.Contains(keyword), p => p.Name.StartsWith(prefix));

await foreach (var batch in query.ToBatchesAsync(p => p.Id,
    batchSize: 1000, cancellationToken: token))
{
    // 逐批处理或导出；不要将全部批次累积到内存中。
    foreach (var product in batch) Console.WriteLine(product.Name);
}
```

- `WhereBetween` 使用包含端点的范围条件，支持数值、日期等具有比较运算符的非空值类型属性。上下限可为空，只添加有值的一端；都为空时保持原查询，上限小于下限时不匹配数据。筛选表达式仍需数据库提供程序支持 SQL 翻译。
- `WhereAny` 将多个表达式用 OR 连接，再与原查询条件按 AND 组合。零个表达式时保持原查询，null 数组或 null 元素会抛异常；不会通过编译委托在内存中筛选。
- `ToBatchesAsync` 返回 `IAsyncEnumerable<IReadOnlyList<T>>`，枚举时才执行查询。默认每批 1000 条，批大小必须大于零，不查询总数；末批不足时结束，恰好整批时需再查询一次确认结束。
- 分批读取按指定键升序执行 `key > 上批最后键`，替换原有排序，不使用不断增大的 Skip。键必须是直接属性、唯一、非空且读取期间稳定，适合自增 int/long；不支持字符串、Guid、枚举或联合键。日期键必须自行保证唯一。
- 输入应为未应用 Skip/Take 的实体查询。每批使用 AsNoTracking，仍遵守查询条件和全局过滤器；处理期间可删除已读记录，但不要修改未读记录的排序键。批次间不保证快照一致，并发新增或修改可能影响结果，需要固定范围时先增加上限筛选，或自行配置事务隔离级别。
- 支持 cancellationToken 和 WithCancellation；同一 DbContext 上按顺序读取和处理，不要并行执行数据库操作。

## 批量插入与原生 BulkCopy

`DbContext.InsertInBatchesAsync` 支持 Pomelo MySQL 和 Microsoft SQL Server，通过运行时适配使用现有提供程序的 BulkCopy，不新增数据库驱动依赖；应用仍需安装对应的 EF 提供程序。SQLite、Oracle 等提供程序目前会明确拒绝。

```csharp
int inserted = await dbContext.InsertInBatchesAsync(entities,
    new BatchInsertOptions
    {
        Mode = BatchInsertMode.Auto, // 优先原生 BulkCopy，不满足条件时使用参数化 SQL
        BatchSize = 1000,           // 没有外部事务时，每批独立提交
        MaxRowsPerStatement = null  // MySQL 默认 1000 行；SQL Server 默认 20 行
    }, cancellationToken: token);
```

立即执行原生 BulkCopy 或参数化多行 INSERT，不需要 SaveChangesAsync，不回填自增 ID 或其他数据库生成值，不添加、分离或修改实体的跟踪状态。不要将同一批实体同时 Add 到上下文，否则后续保存会重复插入。

参数化 SQL 模式下，每条语句会按字段数量进一步限制参数数目（MySQL 60000，SQL Server 2090），且最多 1000 行。大文本、二进制数据仍可能超出 MySQL max_allowed_packet，应减小 MaxRowsPerStatement；目前不按字节大小自动拆分。批次输入只枚举一次，内存中保留当前批次，不接受 null 元素。

`Mode` 有三种选择：`Auto` 默认优先使用 MySqlBulkCopy / SqlBulkCopy，不可用时回退参数化 SQL；`ParameterizedSql` 强制参数化 SQL；`NativeBulkCopy` 要求原生能力，不满足时抛异常。MySQL 原生模式需要连接串 `AllowLoadLocalInfile=true` 和服务端 `local_infile=ON`，否则 Auto 回退。`MaxRowsPerStatement` 仅限制参数化语句；`BatchSize` 同时限制两种模式的批次大小。两种模式均不回填自增 ID。

从 EF 元数据读取表、列和类型转换，排除 ValueGenerated 非 Never 或禁止保存的字段，包括自增、计算及配置为数据库生成默认值的字段。这些字段即使实体有值也不会写入。仅支持有主键的简单单表映射，拒绝继承、Owned、Complex、实体拆表、表共享及需插入的影子/字段属性；关联实体不会自动插入。

存在 DbContext.CurrentTransaction 时复用它，不提交或回滚调用方事务。否则每个 BatchSize 批次自行开启事务，批内多条语句全部成功才提交，失败时由事务释放回滚；之前已提交的批次保留。调用方事务内发生异常或取消后，调用方必须回滚，不能继续提交部分成功的语句。若需整个导入原子提交：

```csharp
await unitOfWork.BeginTransactionAsync(token); // ISimpleUnitOfWork，与 dbContext 同一作用域
try
{
    await dbContext.InsertInBatchesAsync(entities, cancellationToken: token);
    await unitOfWork.CommitTransactionAsync(token); // 无需 SaveChanges
}
catch (Exception original)
{
    try { await unitOfWork.RollbackTransactionAsync(CancellationToken.None); }
    catch (Exception rollback) { original.Data["RollbackException"] = rollback; }
    throw;
}
```

此方法直接执行 DbCommand，不经过 SaveChanges/EF 命令拦截器、审计或全局查询过滤器；不自动重试，拒绝启用了自动重试策略或环境事务的上下文。超时沿用 EF CommandTimeout（未配置时 30 秒），支持取消；连接原本关闭时由方法打开并关闭，原本打开时保持打开。同一个 DbContext 上不能并行执行。

## 条件更新与删除

```csharp
int updated = await products.ExecuteUpdateAsync(p => p.Price < 0,
    setters => setters.SetProperty(p => p.Price, 0m), token);
int deleted = await products.ExecuteDeleteAsync(p => !p.Enabled, token);
```

这两个方法由 EF 翻译为集合 SQL，立即执行，无需 SaveChangesAsync；遵守全局查询过滤器，不刷新已跟踪实体。需要乐观并发控制时，将版本条件加入 predicate 并检查影响行数。

普通 AddRange、UpdateRange、RemoveRange 属于 EF 跟踪操作，需要通过 ISimpleUnitOfWork 保存。

## 版本与验证

目标框架为 .NET 8，EF Core 8.0.22。运行测试与内存 SQLite 示例：

```powershell
dotnet test M.Simple.EntityFrameworkCore.Test/M.Simple.EntityFrameworkCore.Test.csproj
dotnet run --project M.Simple.EntityFrameworkCore.Sample/M.Simple.EntityFrameworkCore.Sample.csproj
```

本仓库不再维护独立 MySQL / SQL Server 适配包及其注册快捷方法。直接引用核心包和数据库提供程序，并自行配置 DbContext；原生批量写入由核心包 InsertInBatchesAsync 提供。
