using System.Data.Entity.Infrastructure;
using System.Data.Entity.SqlServer;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Web;
using System.Web.Http;
using SportsWeek.DTOs;
using SportsWeek.Infrastructure;
using SportsWeek.Models;

namespace SportsWeek.Controllers
{
    public class UserController : SportsApiController
    {
        private static readonly string[] Roles = { "Admin", "Mod", "Captain", "User" };
        private const int MinPasswordLength = 8;

        //check the password on the server and set the login cookie for the next requests
        [HttpPost, AllowAnonymous]
        public HttpResponseMessage login(LoginDTO input)
        {
            var regNo = input == null ? null : (input.registration_no ?? "").Trim();
            if (string.IsNullOrEmpty(regNo) || string.IsNullOrEmpty(input.password))
            {
                return Fail(HttpStatusCode.BadRequest, "Registration number and password are required.");
            }

            var address = HttpContext.Current == null ? "" : HttpContext.Current.Request.UserHostAddress;
            var throttleKey = regNo.ToLowerInvariant() + "|" + address;
            if (LoginThrottle.IsBlocked(throttleKey))
            {
                return Fail((HttpStatusCode)429, "Too many wrong attempts. Please try again in 10 minutes.");
            }

            var user = db.Users.FirstOrDefault(u => u.registration_no == regNo);
            if (user == null || !PasswordHasher.Verify(input.password, user.password))
            {
                LoginThrottle.Failed(throttleKey);
                return Fail(HttpStatusCode.Unauthorized, "Invalid registration number or password.");
            }
            LoginThrottle.Succeeded(throttleKey);

            // Accounts from before hashing was added are upgraded the first time they log in.
            if (!PasswordHasher.IsHashed(user.password))
            {
                user.password = PasswordHasher.Hash(input.password);
                db.SaveChanges();
            }

            var response = Success(new { user.id, user.name, user.registration_no, user.role });
            LoginCookie.Set(response, Request, TokenService.Create(user.id));
            return response;
        }

        [HttpPost, AllowAnonymous]
        public HttpResponseMessage logout()
        {
            var response = Request.CreateResponse(HttpStatusCode.OK);
            LoginCookie.Clear(response, Request);
            return response;
        }

        //one page of the users; search looks in the name and the registration number
        [HttpGet, Authorize(Roles = AdminOnly)]
        public HttpResponseMessage UserList(string search = null, string role = null, int page = 1, int pageSize = 25)
        {
            var users = db.Users.AsQueryable();
            if (!string.IsNullOrWhiteSpace(search))
            {
                search = search.Trim();
                users = users.Where(u => SqlFunctions.CharIndex(search, u.name) > 0 || SqlFunctions.CharIndex(search, u.registration_no) > 0);
            }
            if (!string.IsNullOrWhiteSpace(role)) users = users.Where(u => u.role == role);
            return Success(Page(users.OrderBy(u => u.name).ThenBy(u => u.id)
                .Select(u => new { u.id, u.name, u.registration_no, u.role }), page, pageSize));
        }

        //return user on basis of reg number
        [HttpGet]
        public HttpResponseMessage getById(string id)
        {
            var user = db.Users.Where(u => u.registration_no == id)
                .Select(u => new { u.id, u.name, u.registration_no, u.role }).FirstOrDefault();
            if (!IsAdmin && (user == null || user.id != CurrentUserId))
            {
                return Fail(HttpStatusCode.Forbidden, "You can only view your own account.");
            }
            return user == null ? Fail(HttpStatusCode.NotFound, "User not found") : Success(user);
        }

        //registration: everybody starts as a normal user, only an admin can change the role
        [HttpPost, AllowAnonymous]
        public HttpResponseMessage PostUser(UserDTO input)
        {
            var name = input == null ? "" : (input.name ?? "").Trim();
            var regNo = input == null ? "" : (input.registration_no ?? "").Trim();
            if (name.Length == 0 || name.Length > 100 || regNo.Length == 0 || regNo.Length > 30)
            {
                return Fail(HttpStatusCode.BadRequest, "Name and registration number are required.");
            }
            if ((input.password ?? "").Length < MinPasswordLength)
            {
                return Fail(HttpStatusCode.BadRequest, "Password must be at least " + MinPasswordLength + " characters long.");
            }
            if (db.Users.Any(u => u.registration_no == regNo))
            {
                return Fail(HttpStatusCode.Conflict, "This registration number is already registered.");
            }

            db.Users.Add(new User
            {
                name = name,
                registration_no = regNo,
                password = PasswordHasher.Hash(input.password),
                role = "User"
            });
            db.SaveChanges();
            return Success("added");
        }

        //update user on basis of reg number; a password is only changed when one is sent
        [HttpPost, Authorize(Roles = AdminOnly)]
        public HttpResponseMessage updateUser(string id, UserDTO input)
        {
            var user = db.Users.FirstOrDefault(u => u.registration_no == id);
            if (user == null) return Fail(HttpStatusCode.NotFound, "User not found");

            var name = input == null ? "" : (input.name ?? "").Trim();
            var regNo = input == null ? "" : (input.registration_no ?? "").Trim();
            if (name.Length == 0 || name.Length > 100 || regNo.Length == 0 || regNo.Length > 30 || !Roles.Contains(input.role))
            {
                return Fail(HttpStatusCode.BadRequest, "Name, registration number and a valid role are required.");
            }
            if (db.Users.Any(u => u.registration_no == regNo && u.id != user.id))
            {
                return Fail(HttpStatusCode.Conflict, "Another user already has this registration number.");
            }
            if (user.role == "Admin" && input.role != "Admin" && db.Users.Count(u => u.role == "Admin") == 1)
            {
                return Fail(HttpStatusCode.Conflict, "The last admin cannot be changed to another role.");
            }
            if (!string.IsNullOrEmpty(input.password))
            {
                if (input.password.Length < MinPasswordLength)
                {
                    return Fail(HttpStatusCode.BadRequest, "Password must be at least " + MinPasswordLength + " characters long.");
                }
                user.password = PasswordHasher.Hash(input.password);
            }

            user.name = name;
            user.role = input.role;
            user.registration_no = regNo;
            db.SaveChanges();
            return Success("updated");
        }

        //hash every password that is still stored as plain text (run once after upgrading an old database)
        [HttpPost, Authorize(Roles = AdminOnly)]
        public HttpResponseMessage hashOldPasswords()
        {
            var changed = 0;
            foreach (var user in db.Users.ToList())
            {
                if (!string.IsNullOrEmpty(user.password) && !PasswordHasher.IsHashed(user.password))
                {
                    user.password = PasswordHasher.Hash(user.password);
                    changed++;
                }
            }
            db.SaveChanges();
            return Success(new { changed });
        }

        //delete a user on basis of reg number
        [HttpDelete, Authorize(Roles = AdminOnly)]
        public HttpResponseMessage deleteUser(string id)
        {
            var user = db.Users.FirstOrDefault(u => u.registration_no == id);
            if (user == null) return Fail(HttpStatusCode.NotFound, "User not found");
            if (user.id == CurrentUserId) return Fail(HttpStatusCode.Conflict, "You cannot delete your own account.");

            db.Users.Remove(user);
            try
            {
                db.SaveChanges();
            }
            catch (DbUpdateException)
            {
                return Fail(HttpStatusCode.Conflict, "This user has teams, sports or notifications and cannot be deleted.");
            }
            return Success("User deleted successfully");
        }

        //event managers of the current session with the sport assigned to them
        [HttpGet, Authorize(Roles = AdminOnly)]
        public HttpResponseMessage getEventManagers()
        {
            var session = CurrentSession();
            if (session == null) return Fail(HttpStatusCode.NotFound, "No session found.");
            return Success(db.SessionSports
                .Where(s => s.session_id == session.id && s.User.role == "Mod")
                .Select(s => new { s.User.name, s.User.registration_no, Sport = s.Sport.game }).ToList());
        }

        //gender of the logged-in user
        [HttpGet]
        public HttpResponseMessage HandleUser()
        {
            var regNo = CurrentRegNo;
            return Success(db.Students.Where(s => s.reg_no == regNo).Select(s => s.gender).ToList());
        }

        //name of the sport the logged-in event manager runs
        [HttpGet, Authorize(Roles = Staff)]
        public HttpResponseMessage getEmSport()
        {
            var managed = ManagedSport();
            return managed == null
                ? Fail(HttpStatusCode.NotFound, "No sport assigned yet")
                : Success(managed.Sport.game);
        }
    }
}
