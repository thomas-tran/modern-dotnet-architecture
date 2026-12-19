# Cite an article and withdraw it from ServiceMind

Try this lab after Chapter 22. It uses the application’s VPN and payroll workflows, indexed search, and analyst copilot. You need the .NET 10 SDK, PowerShell 7 and a browser. Run from the `samples/ServiceMind.ServiceDesk` folder with fictional data.

```powershell
dotnet run --project src/ServiceMind.ServiceDesk -- --Demo:Data artifacts/knowledge-lab
```

## Search the published revision

1. Open the [Knowledge base](http://127.0.0.1:5082/knowledge.html) as Oliver. Save two article revisions. Give `vpn-certificate` the VPN service, the signed-in-user audience, the title **VPN certificate renewal** and the advice “Check the expiry date shown in the company VPN app.” Give `vpn-profile` the VPN service, the operators-only audience, the title **VPN certificate profile mismatch** and the advice “Review the company client rollout record for a profile mismatch.”
2. As Maya, search for **certificate** with VPN selected. Neither article is searchable before publication. As Oliver, publish both revisions. Search again as Maya. Open the VPN certificate article and note the revision in its citation. As Oliver, repeat the search and compare the results.
3. Optionally add `payroll-deadline` using the Payroll service and signed-in-user audience. Use **Payroll submission deadline** and “Check the approved payroll submission timetable.” Publish it and search using **deadline**.

## Draft, then withdraw

1. Open the [Service desk](http://127.0.0.1:5082/desk.html) as Maya. Report “Certificate renewal reports a profile mismatch” against VPN. As Oliver, open the case and select **Draft from current evidence** for internal review. The draft should cite `vpn-profile` revision 1. Switch to **Requester guidance** and request another draft. This time it should cite `vpn-certificate` revision 1.
2. Keep the requester draft open. In another tab, as Oliver, withdraw `vpn-certificate` revision 1. Return to the desk and choose **Recheck draft**. Expect an unavailable draft notice. As Maya, search again and open or recheck the old citation. The withdrawn version is unavailable. As Oliver, request a new requester draft and observe that the copilot has no matching evidence.
3. Inspect the ticket. Draft generation has left its resolution, queue and priority untouched. For payroll, file “I missed the submission deadline” and ask for requester guidance on that case. It should cite the payroll article. The incident remains open for human action.

The browser requests the exact cited revision from ServiceMind. The server rechecks the active article and the requester’s permissions on each read. Nothing in the application can recall text someone has already viewed or copied. A withdrawn source cannot be served again through search, the citation endpoint or the stored draft.

## Verify the application boundary

```powershell
dotnet build ServiceMind.ServiceDesk.slnx -c Release
& ./scripts/Test-ServiceMindKnowledge.ps1 -Binary ./src/ServiceMind.ServiceDesk/bin/Release/net10.0/ServiceMind.ServiceDesk.exe -DataPath "artifacts/knowledge-test-$([guid]::NewGuid())"
```

On macOS or Linux, omit `.exe`. Add `-VerifyRankerFixture` with Node.js installed to test the optional Ollama-compatible selector. The fixture accepts one permitted VPN selection and returns an invalid payroll selection to exercise deterministic fallback. It tests the integration contract. An evaluation of a real model needs held-out cases and timing evidence. The optional adapter uses Ollama’s structured response format. [Ollama generation API](https://docs.ollama.com/api/generate)

The [knowledge store](../src/ServiceMind.ServiceDesk/Knowledge/KnowledgeStore.cs) commits publication and the term index together. The [copilot](../src/ServiceMind.ServiceDesk/Knowledge/AnalystCopilot.cs) stores the case revision and citation rather than a copy of the recommendation. Review which checks run before candidate selection and which run after it. The [production integration suite](../../../docs/servicemind/LOCAL-PRODUCTION-VERIFICATION.md) uses distinct signed operator and publisher identities. The local Oliver fixture holds both permissions so readers can complete the lab alone.
