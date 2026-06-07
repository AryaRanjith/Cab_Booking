using Microsoft.AspNetCore.Mvc;
using ZoomRide.Core.DTOs;
using ZoomRide.Core.Interfaces;

/* 
 * ==============================================================================
 * WHAT IS A NAMESPACE?
 * ==============================================================================
 * A "namespace" is like a folder or a surname for your code.
 * Imagine you have a class called "AuthController", and another library you downloaded 
 * also has a class called "AuthController". The computer would get confused!
 * 
 * By putting our code inside "namespace ZoomRide.API.Controllers", we are giving 
 * it a full name: "ZoomRide.API.Controllers.AuthController". 
 * It's just a way to keep your code organized so names don't clash.
 */
namespace ZoomRide.API.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class AuthController : ControllerBase
    {
        /*
         * ==============================================================================
         * WHY IS THERE A "SERVICE" INSIDE A "CONTROLLER"?
         * ==============================================================================
         * A Controller is like a Waiter at a restaurant. 
         * The Waiter's ONLY job is to:
         *   1. Take your order (receive the HTTP request).
         *   2. Hand the order to the Chef.
         *   3. Bring the food back to you (send the HTTP response).
         * 
         * The Waiter SHOULD NOT be cooking the food. That makes the Waiter too slow!
         * 
         * The "Service" (IAuthService) is the Chef. The Service has all the complex logic 
         * (checking passwords, hashing, talking to the database).
         * 
         * So, we put the Service INSIDE the Controller so the Waiter has a Chef to talk to!
         * 
         * ==============================================================================
         * WHAT DO THESE WORDS MEAN?
         * ==============================================================================
         * 1. "private": This means ONLY the AuthController is allowed to use this specific Service. 
         *               No other file can accidentally use this Controller's Chef.
         * 
         * 2. "readonly": This means once the Service is assigned to this variable, 
         *                it CANNOT be changed or deleted accidentally while the program is running.
         *                It keeps the code safe.
         * 
         * 3. "IAuthService": This is the "Type" of the variable. It stands for "Interface Auth Service".
         *                    It's a contract that says "This variable will hold a Chef that knows how to login and register."
         * 
         * 4. "_authService": This is just the name of the variable. In C#, we put an underscore "_" 
         *                    at the start of "private" variables so we can easily spot them in the code.
         */
        private readonly IAuthService _authService;

        /*
         * ==============================================================================
         * THE CONSTRUCTOR (DEPENDENCY INJECTION)
         * ==============================================================================
         * This block of code below is called a "Constructor". Notice it has the exact 
         * same name as the class ("AuthController").
         * 
         * A Constructor is a special function that runs EXACTLY ONCE when the Controller is born.
         * 
         * Imagine the Waiter (Controller) shows up for work. They need a Chef (Service) to do their job.
         * Instead of the Waiter going out and hiring a Chef themselves, the Restaurant Manager (.NET Core) 
         * Hires the Chef and hands the Chef to the Waiter as soon as the Waiter walks in the door.
         * 
         * This concept is called "Dependency Injection".
         * 
         * Breakdown:
         * 1. "public AuthController": The constructor is public so .NET can access it.
         * 2. "(IAuthService authService)": .NET magically passes a fully working Service into the parentheses.
         * 3. "_authService = authService;": We take the Service that .NET gave us (authService) 
         *                                   and save it in our private, safe variable (_authService) 
         *                                   so we can use it later in our Login/Register functions!
         */
        public AuthController(IAuthService authService)
        {
            _authService = authService;
        }

        // Example of how the Controller uses the Service later:
        [HttpPost("login")]
        public async Task<IActionResult> Login([FromBody] LoginDto loginDto)
        {
            // The Waiter (Controller) is handing the data to the Chef (Service)!
            // This keeps the Controller extremely clean and short.
            var result = await _authService.LoginAsync(loginDto);
            
            if (result == null)
                return Unauthorized(new { message = "Invalid email or password." });

            return Ok(result);
        }
    }
}
