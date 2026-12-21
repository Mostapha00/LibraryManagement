using Microsoft.EntityFrameworkCore;
namespace LibraryManagement.Data;

public class SqliteLibrary(DbContextOptions<SqliteLibrary> options) : ApplicationDbContext(options);
