/**
 * Whether new agencies may sign up. Demo deployments set SIGNUP_OPEN=false (people join by invitation);
 * keep it in step with the API's Auth__AllowRegistration. Read on the server only.
 */
export function signUpOpen(): boolean {
  return process.env.SIGNUP_OPEN !== 'false';
}
