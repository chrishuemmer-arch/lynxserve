using LynxServe.Models;
using Microsoft.EntityFrameworkCore;

namespace LynxServe.Data;

public class OrderDbContext(DbContextOptions<OrderDbContext> options) : DbContext(options)
{
    public DbSet<Order> Orders => Set<Order>();
    public DbSet<Product> Products => Set<Product>();
    public DbSet<ProductOptionGroup> ProductOptionGroups => Set<ProductOptionGroup>();
    public DbSet<ProductOption> ProductOptions => Set<ProductOption>();
    public DbSet<ProductOptionGroupAssignment> ProductOptionGroupAssignments => Set<ProductOptionGroupAssignment>();
    public DbSet<TablePayment> TablePayments => Set<TablePayment>();
    public DbSet<JournalEntry> JournalEntries => Set<JournalEntry>();
    public DbSet<ZReport> ZReports => Set<ZReport>();
    public DbSet<ReceiptRecord> Receipts => Set<ReceiptRecord>();
    public DbSet<AdminSettings> AdminSettings => Set<AdminSettings>();
    public DbSet<AppUser> Users => Set<AppUser>();
    public DbSet<UserCashBalance> UserCashBalances => Set<UserCashBalance>();
}
