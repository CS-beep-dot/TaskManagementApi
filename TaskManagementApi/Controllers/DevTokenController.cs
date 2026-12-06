using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using System.Security.Claims;
using System.Text;
using TaskManagementApi.Configuration;

namespace TaskManagementApi.Controllers
{
    [ApiController]
    [Route("api/dev/token")]
    [AllowAnonymous]
    public class DevTokenController : ControllerBase
    {
        private readonly JwtOptions _jwt;
        private readonly IWebHostEnvironment _env;

        public DevTokenController(IOptions<JwtOptions> jwtOptions, IWebHostEnvironment env)
        {
            _jwt = jwtOptions.Value;
            _env = env;
        }

        public record TokenRequest(int UserId, string Role);

        [HttpPost]
        public IActionResult Create(TokenRequest request)
        {
            if (!_env.IsDevelopment())
            {
                return NotFound();
            }

            var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_jwt.SigningKey!));

            var descriptor = new SecurityTokenDescriptor
            {
                Issuer = _jwt.Issuer,
                Audience = _jwt.Audience,
                Expires = DateTime.UtcNow.AddMinutes(_jwt.LifetimeMinutes),
                Subject = new ClaimsIdentity(new[]
                {
                    new Claim("sub", request.UserId.ToString()),
                    new Claim("role", request.Role)
                }),
                SigningCredentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256)
            };

            var token = new JsonWebTokenHandler().CreateToken(descriptor);
            return Ok(new { token });
        }  
    }
}
