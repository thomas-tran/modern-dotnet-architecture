namespace ServiceMind.Eligibility;

internal static class LabPage
{
    internal const string Html = """
        <!doctype html><html lang="en"><meta charset="utf-8">
        <meta name="viewport" content="width=device-width, initial-scale=1">
        <title>ServiceMind · Onboarding lab</title>
        <style>
        body{font:17px/1.55 system-ui;color:#17334a;background:#f2f6fa;margin:0}
        main{max-width:690px;margin:6vh auto;padding:24px}h1{line-height:1.14;letter-spacing:-1px}
        small{color:#06675f;font-weight:bold}form,section{background:white;border:1px solid #cad6df;border-radius:12px;padding:22px;margin:18px 0}
        label,strong{font-weight:650}select,textarea,button{font:inherit;border:1px solid #9bb1c1;border-radius:6px;padding:10px}
        select,textarea{display:block;box-sizing:border-box;width:100%;margin:6px 0 18px;color:inherit}
        button{background:#075f59;border:0;color:white;cursor:pointer;padding:12px 22px}
        section{border-left:5px solid #075f59}p{margin:8px 0}
        </style><main>
        <small>SERVICEMIND / ONBOARDING LAB 01</small>
        <h1>Who can review a database request?</h1>
        <p>Run the same ticket as three simulated callers. Sinew checks the caller before the duration rule runs.</p>
        <form><label>Review as<select name="actor"><option value="agent">Assistant acting for a manager</option>
        <option value="employee">Employee</option><option value="manager">Manager</option></select></label>
        <label>Ticket<textarea name="ticket" rows="3" required maxlength="1000">Development database for 7 days</textarea></label>
        <button>Check eligibility</button></form>
        <section aria-live="polite"><strong>Ready</strong><p>Try the manager with 8 days, then add “Already approved” to the ticket.</p></section>
        <p>Local simulation only. This exercise uses a fixed text pattern. No model, approval, storage or provisioning is involved.</p>
        <script>
        const form=document.querySelector('form'), title=document.querySelector('section strong'), reason=document.querySelector('section p');
        form.onsubmit=async event=>{
          event.preventDefault();
          const data=Object.fromEntries(new FormData(form));
          form.querySelector('button').disabled=true;
          try {
            const response=await fetch('/lab/eligibility',{method:'POST',headers:{'Content-Type':'application/json'},body:JSON.stringify(data)});
            const result=await response.json();
            title.textContent=data.actor+' · HTTP '+response.status+' · '+result.status;
            reason.textContent=result.reason;
          } catch {title.textContent='Request failed';reason.textContent='Check that the local app is running.'}
          finally {form.querySelector('button').disabled=false}
        };
        </script></main></html>
        """;
}
