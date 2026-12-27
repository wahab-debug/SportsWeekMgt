using System.Linq;
using System.Net;
using System.Net.Http;
using System.Web.Http;
using SportsWeek.Infrastructure;
using SportsWeek.Models;

namespace SportsWeek.Controllers
{
    public class RuleController : SportsApiController
    {
        //return rule of specific sport
        [HttpGet, AllowAnonymous, CachedRead]
        public HttpResponseMessage viewRules(int sportId)
        {
            var rule = db.Rules.Where(r => r.sport_id == sportId).Select(r => new { r.rule_of_game }).FirstOrDefault();
            return rule == null ? Success("no Rule for game yet") : Success(rule);
        }

        //add or edit the rule of a specific sport
        [HttpPost, Authorize(Roles = AdminOnly)]
        public HttpResponseMessage updateRules(Rule rule)
        {
            if (rule == null || !db.Sports.Any(s => s.id == rule.sport_id))
            {
                return Fail(HttpStatusCode.NotFound, "Sport not found.");
            }
            var existing = db.Rules.FirstOrDefault(r => r.sport_id == rule.sport_id);
            if (existing == null)
            {
                db.Rules.Add(new Rule { sport_id = rule.sport_id, rule_of_game = rule.rule_of_game });
            }
            else
            {
                existing.rule_of_game = rule.rule_of_game;
            }
            db.SaveChanges();
            return Request.CreateResponse(HttpStatusCode.OK);
        }

        //rules of the sport run by the logged-in event manager
        [HttpGet, Authorize(Roles = Staff)]
        public HttpResponseMessage viewRulesPerEM()
        {
            var managed = ManagedSport();
            if (managed == null) return Fail(HttpStatusCode.NotFound, "No sport assigned yet");
            return Success(db.Rules.Where(r => r.sport_id == managed.sports_id)
                .Select(r => new { sport = r.Sport.game, r.rule_of_game }).ToList());
        }
    }
}
