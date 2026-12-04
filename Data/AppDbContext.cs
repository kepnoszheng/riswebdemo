using Microsoft.EntityFrameworkCore;
using RisWebDemo.Models;

namespace RisWebDemo.Data;

/// <summary>EF Core 上下文。演示项目使用 SQLite，切换 Oracle 只需替换 Provider。</summary>
public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

    public DbSet<User> Users => Set<User>();
    public DbSet<Department> Departments => Set<Department>();
    public DbSet<Modality> Modalities => Set<Modality>();
    public DbSet<ExamItem> ExamItems => Set<ExamItem>();
    public DbSet<Patient> Patients => Set<Patient>();
    public DbSet<Exam> Exams => Set<Exam>();
    public DbSet<Report> Reports => Set<Report>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();

    public DbSet<WorkloadConfigItem> WorkloadConfigs => Set<WorkloadConfigItem>();

    public DbSet<WorkloadTemplate> WorkloadTemplates => Set<WorkloadTemplate>();

    public DbSet<ReportField> ReportFields => Set<ReportField>();

    public DbSet<ReportDefinition> ReportDefinitions => Set<ReportDefinition>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<User>().HasIndex(u => u.Username).IsUnique();
        modelBuilder.Entity<Patient>().HasIndex(p => p.PatientNo).IsUnique();
        modelBuilder.Entity<Exam>().HasIndex(e => e.ExamNo).IsUnique();
        modelBuilder.Entity<WorkloadConfigItem>().HasIndex(c => c.Code).IsUnique();
        modelBuilder.Entity<ReportField>().HasIndex(f => f.Key).IsUnique();
        modelBuilder.Entity<ReportDefinition>().HasIndex(d => d.Code).IsUnique();

        // 报告与检查一对一
        modelBuilder.Entity<Report>()
            .HasOne(r => r.Exam)
            .WithOne()
            .HasForeignKey<Report>(r => r.ExamId)
            .OnDelete(DeleteBehavior.Cascade);

        // 检查与患者、项目、设备的关联不级联删除，避免误删主数据
        modelBuilder.Entity<Exam>()
            .HasOne(e => e.Patient).WithMany()
            .HasForeignKey(e => e.PatientId).OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<Exam>()
            .HasOne(e => e.ExamItem).WithMany()
            .HasForeignKey(e => e.ExamItemId).OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<Exam>()
            .HasOne(e => e.Modality).WithMany()
            .HasForeignKey(e => e.ModalityId).OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<Exam>()
            .HasOne(e => e.Department).WithMany()
            .HasForeignKey(e => e.DepartmentId).OnDelete(DeleteBehavior.Restrict);
    }
}
