namespace SportsWeek.DTOs
{
    public class LoginDTO
    {
        public string registration_no { get; set; }
        public string password { get; set; }
    }

    public class UserDTO
    {
        public string name { get; set; }
        public string registration_no { get; set; }
        public string password { get; set; }
        public string role { get; set; }
    }
}
