namespace SmartDogSystem
{
    public class User
    {
        [System.ComponentModel.DataAnnotations.Key]
        public string Id { get; set; } = string.Empty;
        public string Pw { get; set; } = string.Empty;
        public string? Name { get; set; }
        public string? Phone { get; set; }
        public string? Email { get; set; }
        public string? Gender { get; set; }
        public string? Role { get; set; }
    }
}
