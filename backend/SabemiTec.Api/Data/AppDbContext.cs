using Microsoft.EntityFrameworkCore;
using SabemiTec.Api.Models;

namespace SabemiTec.Api.Data;

public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options)
    {
    }

    public DbSet<RawEventLog> RawEventLogs => Set<RawEventLog>();

    public DbSet<ContratoStatus> ContratoStatus => Set<ContratoStatus>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<RawEventLog>(entity =>
        {
            entity.ToTable("LogEventosBrutos");
            entity.HasKey(e => e.Id);

            entity.Property(e => e.IdTransacao).IsRequired().HasMaxLength(100);
            // Garante, no nível do banco, que id_transacao nunca se repete — é essa
            // constraint que sustenta a idempotência mesmo sob concorrência.
            entity.HasIndex(e => e.IdTransacao).IsUnique().HasDatabaseName("UQ_LogEventosBrutos_IdTransacao");

            entity.Property(e => e.IdContrato).IsRequired().HasMaxLength(100);
            entity.HasIndex(e => e.IdContrato);

            entity.Property(e => e.Valor).HasColumnType("decimal(18,2)");
            entity.Property(e => e.StatusBanco).HasMaxLength(50);
            entity.Property(e => e.MensagemErro).HasMaxLength(500);

            // "nvarchar(max)" é um tipo de coluna específico do SQL Server; noutros
            // providers relacionais (ex.: SQLite nos testes de integração) o tipo
            // default para string já é ilimitado, então aplicamos a anotação só
            // quando o provider ativo é de fato o SQL Server.
            if (Database.IsSqlServer())
            {
                entity.Property(e => e.PayloadJson).HasColumnType("nvarchar(max)");
            }

            entity.Property(e => e.StatusProcessamento)
                  .HasConversion<string>()
                  .HasMaxLength(20);
        });

        modelBuilder.Entity<ContratoStatus>(entity =>
        {
            entity.ToTable("StatusContrato");
            entity.HasKey(e => e.IdContrato);

            entity.Property(e => e.IdContrato).HasMaxLength(100);
            entity.Property(e => e.UltimoStatusBanco).HasMaxLength(50);
            entity.Property(e => e.UltimoValor).HasColumnType("decimal(18,2)");
            entity.Property(e => e.UltimaTransacaoId).HasMaxLength(100);
        });
    }
}
