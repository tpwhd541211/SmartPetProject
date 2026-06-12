using Microsoft.EntityFrameworkCore;

namespace SmartDogSystem
{
    public class UserData : DbContext
    {
        protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
        {
            optionsBuilder.UseSqlite("Data Source = membersDB.db");
        }
        public DbSet<User>? Users { get; set; }
    }
}
