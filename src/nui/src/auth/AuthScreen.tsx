import { useEffect, useState, type FormEvent } from 'react';
import { fetchNui, isEnvBrowser, useNuiEvent } from '../lib/nui';
import { Skyline } from './Skyline';
import './auth.css';

type Step = 'signup' | 'login' | 'create';

export function AuthScreen({ finish }: { finish: () => void }) {
  const [step, setStep] = useState<Step>('login');
  const [error, setError] = useState('');
  const [busy, setBusy] = useState(false);
  const [visible, setVisible] = useState(false);
  const signup = step === 'signup';
  const creating = step === 'create';
  const title = creating ? 'Create character' : signup ? 'Sign up' : 'Login';

  function change(next: Step) {
    setStep(next);
    setVisible(false);
    setError('');
  }

  useNuiEvent<{verified:boolean; error:string}>('auth:result', result => {
    setBusy(false);
    if (result.verified) change('create');
    setError(result.error);
  });

  useEffect(() => {
    if (!busy) return;
    const id = window.setTimeout(() => {
      setBusy(false);
      setError('No response from the server. Please try again.');
    }, 18000);
    return () => window.clearTimeout(id);
  }, [busy]);

  async function submit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    if (busy) return;
    const values = Object.fromEntries(new FormData(event.currentTarget));
    if (signup && values.password !== values.confirm) {
      setError('Passwords do not match.');
      return;
    }
    setBusy(true);
    setError('');
    if (isEnvBrowser()) {
      setBusy(false);
      if (signup) change('create'); else finish();
      return;
    }
    try {
      const response = await fetchNui('auth:submit', { action: step, ...values });
      if (!response.ok) throw new Error();
    } catch {
      setError('Could not contact the game. Please retry.');
      setBusy(false);
    }
  }

  return <main className="auth">
    <section className="auth-scene">
      <Skyline/>
      <div className="auth-brand"><i/> ENHANCED</div>
      <div className="auth-caption"><span>LOS SANTOS &nbsp; / &nbsp; SAN ANDREAS</span>
        <h1>Your story<br/>starts here<span>.</span></h1>
      </div>
    </section>
    <section className="auth-side">
      <div className="auth-box">
        <small>ENHANCED &nbsp; / &nbsp; {creating ? 'IDENTITY' : 'ACCOUNT'}</small>
        <h2>{creating ? 'Meet your character' : signup ? 'Create an account' : 'Welcome back'}</h2>
        <p>{creating ? 'Choose your permanent character. You can edit your appearance in the city.' :
          signup ? 'Your account will be linked to this FiveM license.' : 'Log in to continue your story in Los Santos.'}</p>
        {!creating && <div className="auth-tabs">
          {(['signup','login'] as const).map(s => <button key={s} disabled={busy} aria-pressed={s===step}
            onClick={() => change(s)}>{s==='signup' ? 'Sign up' : 'Login'}</button>)}
        </div>}
        <form key={step} onSubmit={submit} autoComplete="off">
          {creating ? <>
            <div className="auth-pair">
              <label>First name<input name="first" required minLength={2} maxLength={24} autoFocus/></label>
              <label>Last name<input name="last" required minLength={2} maxLength={24}/></label>
            </div>
            <label>Date of birth<input type="date" name="dob" min="1900-01-01" max={new Date().toISOString().slice(0,10)} required/></label>
            <label>Character model<select name="model" required defaultValue=""><option value="" disabled>Choose a model</option>
              <option value="male">Male</option><option value="female">Female</option></select></label>
          </> : <>
            <label>Username<input name="username" placeholder="Enter username" required autoFocus
              pattern="[a-zA-Z0-9_]{3,24}" title="3–24 letters, digits or underscores" maxLength={24} spellCheck={false}/></label>
            <label>Password<span className="auth-secret">
              <input type={visible?'text':'password'} name="password" required minLength={12} maxLength={128}
                placeholder={signup ? 'At least 12 characters' : 'Enter password'} autoComplete="off"/>
              <button type="button" onClick={()=>setVisible(v=>!v)}>{visible?'Hide':'Show'}</button>
            </span></label>
            {signup && <label>Confirm password<input name="confirm" type="password" placeholder="Repeat password" required maxLength={128} autoComplete="new-password"/></label>}
          </>}
          {error && <div role="alert">{error}</div>}
          <button className="auth-submit" disabled={busy}>{busy?'Please wait…':title}<span aria-hidden="true">→</span></button>
        </form>
      </div>
    </section>
  </main>;
}
