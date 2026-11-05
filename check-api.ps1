# ELZSI automatic API check. Start the API first (Ctrl+F5 in Visual Studio), then run this file.
param(
    [string]$BaseUrl = 'http://localhost:5287',
    [string]$AdminEmail = 'admin@elzsi.com',
    [string]$AdminPassword = 'Change-This-Admin#2026',
    [string]$ManagerEmail = 'manager@elzsi.com',
    [string]$ManagerPassword = 'Change-This-Manager#2026',
    [string]$Manager2Email = 'manager2@elzsi.com',
    [string]$Manager2Password = 'Second-Mgr#2026'
)

$ErrorActionPreference = 'Stop'
$script:Pass = 0
$script:Fail = 0
$script:Failures = New-Object System.Collections.Generic.List[string]

# ------------------------------------------------------------ helpers

function AsList($x) { return @($x | Where-Object { $null -ne $_ }) }

function D($v) {
    if ($v -is [DateTime]) { return $v.ToString('yyyy-MM-dd', [System.Globalization.CultureInfo]::InvariantCulture) }
    return [string]$v
}

function IstDate([int]$Offset) {
    return [DateTime]::UtcNow.AddHours(5.5).AddDays($Offset).ToString('yyyy-MM-dd', [System.Globalization.CultureInfo]::InvariantCulture)
}

function Api([string]$Method, [string]$Path, [string]$Token, $Body) {
    $headers = @{}
    if ($Token) { $headers['Authorization'] = "Bearer $Token" }
    $params = @{ Uri = "$BaseUrl$Path"; Method = $Method; Headers = $headers; UseBasicParsing = $true; TimeoutSec = 60 }
    if ($null -ne $Body) {
        $params['Body'] = ConvertTo-Json -InputObject $Body -Depth 10 -Compress
        $params['ContentType'] = 'application/json; charset=utf-8'
    }

    $status = 0
    $content = ''
    try {
        $resp = Invoke-WebRequest @params
        $status = [int]$resp.StatusCode
        $content = [string]$resp.Content
    }
    catch {
        $ex = $_.Exception
        if ($null -eq $ex.Response) { throw "Cannot reach $BaseUrl. Is the API running (Ctrl+F5)? $($ex.Message)" }
        $status = [int]$ex.Response.StatusCode
        if ($_.ErrorDetails -and $_.ErrorDetails.Message) { $content = [string]$_.ErrorDetails.Message }
        else {
            try { $reader = New-Object System.IO.StreamReader($ex.Response.GetResponseStream()); $content = $reader.ReadToEnd() }
            catch { $content = '' }
        }
    }

    $json = $null
    if ($content) { try { $json = $content | ConvertFrom-Json } catch { $json = $null } }
    return [pscustomobject]@{ Status = $status; Json = $json; Raw = $content }
}

function Detail($r) {
    if ($r.Json -and $r.Json.detail) { return [string]$r.Json.detail }
    if ($r.Json -and $r.Json.errors) { return (ConvertTo-Json -InputObject $r.Json.errors -Compress -Depth 5) }
    if ($r.Raw) { return $r.Raw.Substring(0, [Math]::Min(160, $r.Raw.Length)) }
    return ''
}

function Expect([string]$Name, $r, [int[]]$Codes) {
    if ($Codes -contains $r.Status) {
        Write-Host ("  PASS  {0}  [{1}]" -f $Name, $r.Status) -ForegroundColor Green
        $script:Pass++
    }
    else {
        $msg = "{0}  expected {1}, got {2}. {3}" -f $Name, ($Codes -join ' or '), $r.Status, (Detail $r)
        Write-Host "  FAIL  $msg" -ForegroundColor Red
        $script:Fail++
        $script:Failures.Add($msg)
    }
}

function Assert([string]$Name, [bool]$Condition, [string]$Info = '') {
    if ($Condition) {
        Write-Host ("  PASS  {0}" -f $Name) -ForegroundColor Green
        $script:Pass++
    }
    else {
        $msg = "$Name. $Info"
        Write-Host "  FAIL  $msg" -ForegroundColor Red
        $script:Fail++
        $script:Failures.Add($msg)
    }
}

function Step([string]$Name, [string]$Method, [string]$Path, [string]$Token, $Body, [int[]]$Codes) {
    $r = Api $Method $Path $Token $Body
    Expect $Name $r $Codes
    return $r
}

function Check([string]$Name, [string]$Method, [string]$Path, [string]$Token, $Body, [int[]]$Codes) {
    $null = Step $Name $Method $Path $Token $Body $Codes
}

function Section([string]$Title) { Write-Host ''; Write-Host "== $Title ==" -ForegroundColor Cyan }

# Logins are limited to 10 a minute. If we hit the limit, wait and try again.
function Login([string]$Panel, [string]$Email, [string]$Password) {
    for ($i = 0; $i -lt 3; $i++) {
        $r = Api 'POST' "/api/auth/$Panel/login" '' @{ email = $Email; password = $Password }
        if ($r.Status -ne 429) { return $r }
        Write-Host '  Login limit reached (10 per minute). Waiting 65 seconds...' -ForegroundColor Yellow
        Start-Sleep -Seconds 65
    }
    return $r
}

# ------------------------------------------------------------ dates (Indian time) and names

$run = (Get-Date).ToString('MMddHHmmss')
$today = IstDate 0
$yesterday = IstDate (-1)
$tomorrow = IstDate 1
$lastWeek = IstDate (-7)
$nextWeek = IstDate 7
$nextMonth = IstDate 30
$nextYear = IstDate 365
$monthAgo = IstDate (-30)
$monthStart = $today.Substring(0, 8) + '01'

Write-Host "ELZSI API check against $BaseUrl   (run $run, today $today)" -ForegroundColor Cyan

# ------------------------------------------------------------ 1. sign in

Section '1. Sign in and basic security'
$r = Login 'admin' $AdminEmail $AdminPassword
Expect 'Admin signs in' $r @(200)
if ($r.Status -ne 200) { Write-Host 'Cannot go on without an admin login. Check the e-mail and password at the top of this file.' -ForegroundColor Red; exit 1 }
$A = [string]$r.Json.accessToken
$adminId = [long]$r.Json.user.id

$u = Step 'Admin lists the managers' 'GET' '/api/users?role=Manager&isActive=true&pageSize=100' $A $null @(200)
$m1 = @(AsList $u.Json.items) | Where-Object { $_.email -eq $ManagerEmail } | Select-Object -First 1
$m2 = @(AsList $u.Json.items) | Where-Object { $_.email -eq $Manager2Email } | Select-Object -First 1
if (-not $m1) { Write-Host "Manager $ManagerEmail does not exist. Start the API once with the seed settings." -ForegroundColor Red; exit 1 }
if (-not $m2) {
    $c = Step 'Admin creates manager 2 (it did not exist yet)' 'POST' '/api/users' $A @{ email = $Manager2Email; fullName = 'Second Manager'; password = $Manager2Password; roles = @('Manager') } @(201)
    $m2 = $c.Json
}
if (-not $m2 -or -not $m2.id) { Write-Host 'Manager 2 could not be created.' -ForegroundColor Red; exit 1 }
$m1Id = [long]$m1.id
$m2Id = [long]$m2.id

$r = Login 'manager' $ManagerEmail $ManagerPassword
Expect 'Manager 1 signs in' $r @(200)
$M = [string]$r.Json.accessToken
$r = Login 'manager' $Manager2Email $Manager2Password
Expect 'Manager 2 signs in' $r @(200)
$M2 = [string]$r.Json.accessToken
if (-not $M -or -not $M2) { Write-Host 'Both managers must sign in to continue.' -ForegroundColor Red; exit 1 }

$r = Login 'manager' $AdminEmail $AdminPassword
Expect 'Admin account on the manager login is refused' $r @(403)
$r = Login 'admin' $AdminEmail 'wrong-password'
Expect 'Wrong password is refused' $r @(401)
$r = Login 'admin' 'not-an-email' ''
Expect 'Bad login input is refused' $r @(400)
Check 'Request without a token is refused' 'GET' '/api/projects' '' $null @(401)
Check 'Refresh without a cookie has nothing to renew' 'POST' '/api/auth/refresh' '' $null @(204)
Check 'Logout works' 'POST' '/api/auth/logout' '' $null @(204)

# ------------------------------------------------------------ 2. users

# ------------------------------------------------------------ 2. users

Section '2. Users (admin only)'

# Generate a unique test employee password for this run
$testEmployeePassword = "Eng!$([guid]::NewGuid().ToString('N'))A1"

$emp = Step 'Admin creates an employee' 'POST' '/api/users' $A @{
    email = "check.$run@elzsi.com"
    fullName = "Check Engineer $run"
    phone = '9876500001'
    password = $testEmployeePassword
    roles = @('Site Engineer')
} @(201)

$empId = [long]$emp.Json.id

Check 'The same e-mail again is refused' 'POST' '/api/users' $A @{
    email = "check.$run@elzsi.com"
    fullName = 'Duplicate'
    password = $testEmployeePassword
    roles = @('Site Engineer')
} @(409)

Check 'A weak password is refused' 'POST' '/api/users' $A @{
    email = "weak.$run@elzsi.com"
    fullName = 'Weak'
    password = 'abc'
    roles = @('Manager')
} @(400)
# ------------------------------------------------------------ 3. clients

Section '3. Clients'
$clientA = Step 'Admin creates client A (used for the projects)' 'POST' '/api/clients' $A @{ name = "Check Client A $run"; phone = '9876543210'; email = 'a@check.com'; gstNumber = '29ABCDE1234F1Z5' } @(201)
$clientAId = [long]$clientA.Json.id
Check 'The same client name again is refused' 'POST' '/api/clients' $A @{ name = "Check Client A $run" } @(409)
Check 'Bad client input is refused' 'POST' '/api/clients' $A @{ name = ''; phone = 'abc'; email = 'nope' } @(400)
$clientB = Step 'Admin creates client B' 'POST' '/api/clients' $A @{ name = "Check Client B $run"; phone = '9876543299'; email = 'b@check.com'; gstNumber = '33ABCDE1234F1Z5' } @(201)
$clientBId = [long]$clientB.Json.id
Check 'Admin opens client B' 'GET' "/api/clients/$clientBId" $A $null @(200)
Check 'Admin updates client B' 'PUT' "/api/clients/$clientBId" $A @{ name = "Check Client B $run"; phone = '9876543288'; email = 'b@check.com'; gstNumber = '33ABCDE1234F1Z5' } @(200)
Check 'Admin switches client B off' 'POST' "/api/clients/$clientBId/deactivate" $A $null @(204)
Check 'Admin switches client B on' 'POST' "/api/clients/$clientBId/activate" $A $null @(204)
Check 'Manager can list clients' 'GET' '/api/clients' $M $null @(200)
Check 'Manager cannot create a client' 'POST' '/api/clients' $M @{ name = "Not allowed $run" } @(403)

# ------------------------------------------------------------ 4. projects

Section '4. Projects and who can see them'
$codeA = "CHK-$run-A"
$codeB = "CHK-$run-B"
$pa = Step 'Admin creates project A for manager 1' 'POST' '/api/projects' $A @{ projectCode = $codeA; projectName = "Check Project A $run"; clientId = $clientAId; siteAddress = 'Plot 12, OMR'; city = 'Chennai'; category = 'Commercial'; managerId = $m1Id; startDate = $today; endDate = $nextYear; approvedBudget = 125000000.50; description = 'Created by the check script' } @(201)
$projA = [long]$pa.Json.id
$pb = Step 'Admin creates project B for manager 2' 'POST' '/api/projects' $A @{ projectCode = $codeB; projectName = "Check Project B $run"; clientId = $clientAId; siteAddress = 'Plot 5, ECR'; city = 'Chennai'; category = 'Residential'; managerId = $m2Id; startDate = $today; endDate = $nextYear; approvedBudget = 50000000; description = 'Created by the check script' } @(201)
$projB = [long]$pb.Json.id
Check 'The same project code again is refused' 'POST' '/api/projects' $A @{ projectCode = $codeA; projectName = 'Duplicate'; clientId = $clientAId; siteAddress = 'x'; city = 'x'; category = 'Commercial'; managerId = $m1Id; startDate = $today; endDate = $nextMonth; approvedBudget = 1 } @(409)
Check 'End date before start date is refused' 'POST' '/api/projects' $A @{ projectCode = "BAD-$run"; projectName = 'Bad'; clientId = $clientAId; siteAddress = 'x'; city = 'x'; category = 'Commercial'; managerId = $m1Id; startDate = $nextMonth; endDate = $today; approvedBudget = -5 } @(400)
$list = Step 'Admin lists all projects' 'GET' '/api/projects?pageSize=100' $A $null @(200)
$codes = @(AsList $list.Json.items | ForEach-Object { $_.projectCode })
Assert 'Admin sees both new projects' (($codes -contains $codeA) -and ($codes -contains $codeB))

$g = Step 'Admin opens project A' 'GET' "/api/projects/$projA" $A $null @(200)
$rv = $g.Json.rowVersion
$projBody = @{ projectName = "Check Project A $run"; clientId = $clientAId; siteAddress = 'Plot 12, OMR'; city = 'Chennai'; category = 'Commercial'; managerId = $m1Id; startDate = $today; endDate = $nextYear; approvedBudget = 125000000.50; description = 'Edited'; rowVersion = $rv }
Check 'Admin updates project A' 'PUT' "/api/projects/$projA" $A $projBody @(200)
Check 'Updating with the old version is refused (two people editing)' 'PUT' "/api/projects/$projA" $A $projBody @(409)
Check 'Project A moves to In progress' 'POST' "/api/projects/$projA/status" $A @{ status = 'InProgress' } @(200)
Check 'Project A cannot go back to Planning' 'POST' "/api/projects/$projA/status" $A @{ status = 'Planning' } @(422)
Check 'Project B moves to In progress' 'POST' "/api/projects/$projB/status" $A @{ status = 'InProgress' } @(200)
Check 'Admin lists the members of project A' 'GET' "/api/projects/$projA/members" $A $null @(200)
Check 'Admin adds manager 2 to project A' 'POST' "/api/projects/$projA/members" $A @{ userId = $m2Id } @(204)
Check 'Adding the same member again is refused' 'POST' "/api/projects/$projA/members" $A @{ userId = $m2Id } @(409)
Check 'Admin removes manager 2 from project A' 'DELETE' "/api/projects/$projA/members/$m2Id" $A $null @(204)
Check 'The project manager cannot be removed' 'DELETE' "/api/projects/$projA/members/$m1Id" $A $null @(422)
Check 'A client with open projects cannot be switched off' 'POST' "/api/clients/$clientAId/deactivate" $A $null @(422)

$ml = Step 'Manager 1 lists his projects' 'GET' '/api/projects?pageSize=100' $M $null @(200)
$mcodes = @(AsList $ml.Json.items | ForEach-Object { $_.projectCode })
Assert 'Manager 1 sees his project and NOT manager 2''s' (($mcodes -contains $codeA) -and ($mcodes -notcontains $codeB))
Check 'Manager 1 opens manager 2''s project: not found' 'GET' "/api/projects/$projB" $M $null @(404)
Check 'Manager 1 opens its members: not found' 'GET' "/api/projects/$projB/members" $M $null @(404)
Check 'Manager cannot create a project' 'POST' '/api/projects' $M @{ projectCode = "X-$run"; projectName = 'X'; clientId = $clientAId; siteAddress = 'x'; city = 'x'; category = 'Commercial'; managerId = $m1Id; startDate = $today; endDate = $nextMonth; approvedBudget = 1 } @(403)

# ------------------------------------------------------------ 5. trades

Section '5. Worker trades'
$tl = Step 'Admin lists the trades' 'GET' '/api/worker-trades' $A $null @(200)
$trades = @(AsList $tl.Json)
Assert 'There are trades to choose from' ($trades.Count -gt 0)
$tradeId = [long]$trades[0].id
$nt = Step 'Admin creates a trade' 'POST' '/api/worker-trades' $A @{ name = "Check Trade $run" } @(201)
$newTradeId = [long]$nt.Json.id
Check 'The same trade name again is refused' 'POST' '/api/worker-trades' $A @{ name = "Check Trade $run" } @(409)
Check 'Admin renames the trade' 'PUT' "/api/worker-trades/$newTradeId" $A @{ name = "Check Trade $run" } @(200)
Check 'Admin switches the trade off' 'POST' "/api/worker-trades/$newTradeId/deactivate" $A $null @(204)
Check 'Admin switches the trade on' 'POST' "/api/worker-trades/$newTradeId/activate" $A $null @(204)
Check 'Manager can list trades' 'GET' '/api/worker-trades' $M $null @(200)
Check 'Manager cannot create a trade' 'POST' '/api/worker-trades' $M @{ name = "Not allowed $run" } @(403)

# ------------------------------------------------------------ 6. workers

Section '6. Workers and who can see them'
$w1 = Step 'Admin creates worker 1 with no project' 'POST' '/api/workers' $A @{ fullName = "Check Worker One $run"; phone = '9876500002'; tradeId = $tradeId; wageType = 'Daily'; wageRate = 800; joiningDate = $lastWeek } @(201)
$w1Id = [long]$w1.Json.id
Assert 'The worker code is generated' ([string]$w1.Json.workerCode -like 'WRK-*')
$wl = Step 'Manager 1 lists workers' 'GET' '/api/workers?pageSize=100' $M $null @(200)
$wids = @(AsList $wl.Json.items | ForEach-Object { [long]$_.id })
Assert 'Manager 1 cannot see a worker who is on no project yet' ($wids -notcontains $w1Id)
Check 'Admin assigns worker 1 to project A' 'POST' "/api/workers/$w1Id/assignments" $A @{ projectId = $projA; fromDate = $lastWeek; toDate = $null } @(204)
Check 'Overlapping assignment is refused' 'POST' "/api/workers/$w1Id/assignments" $A @{ projectId = $projA; fromDate = $yesterday; toDate = $null } @(409)
$al = Step 'Admin lists the assignments of worker 1' 'GET' "/api/workers/$w1Id/assignments" $A $null @(200)
$assignId = [long](@(AsList $al.Json))[0].id
$wg = Step 'Admin opens worker 1' 'GET' "/api/workers/$w1Id" $A $null @(200)
Check 'Admin updates worker 1' 'PUT' "/api/workers/$w1Id" $A @{ fullName = "Check Worker One $run"; phone = '9876500003'; tradeId = $tradeId; wageType = 'Daily'; wageRate = 850; joiningDate = $lastWeek; rowVersion = $wg.Json.rowVersion } @(200)
Check 'Worker 1 goes on leave' 'POST' "/api/workers/$w1Id/status" $A @{ status = 'OnLeave' } @(200)
Check 'Worker 1 is active again' 'POST' "/api/workers/$w1Id/status" $A @{ status = 'Active' } @(200)
Check 'Admin lists the workers of project A' 'GET' "/api/workers?projectId=$projA&status=Active&sortBy=name" $A $null @(200)
$wl = Step 'Manager 1 lists workers again' 'GET' '/api/workers?pageSize=100' $M $null @(200)
$wids = @(AsList $wl.Json.items | ForEach-Object { [long]$_.id })
Assert 'Manager 1 now sees worker 1' ($wids -contains $w1Id)
$w2 = Step 'Manager 1 creates worker 2 on his project' 'POST' '/api/workers' $M @{ fullName = "Check Worker Two $run"; phone = '9876500004'; tradeId = $tradeId; wageType = 'Daily'; wageRate = 700; joiningDate = $lastWeek; projectId = $projA } @(201)
$w2Id = [long]$w2.Json.id
Check 'Manager must choose a project for a new worker' 'POST' '/api/workers' $M @{ fullName = 'No Project'; tradeId = $tradeId; wageType = 'Daily'; wageRate = 700; joiningDate = $lastWeek } @(422)
Check 'Manager cannot add a worker to another manager''s project' 'POST' '/api/workers' $M @{ fullName = 'Wrong Project'; tradeId = $tradeId; wageType = 'Daily'; wageRate = 700; joiningDate = $lastWeek; projectId = $projB } @(404)
Check 'Bad worker input is refused' 'POST' '/api/workers' $A @{ fullName = ''; phone = 'abc'; tradeId = 0; wageType = 'Daily'; wageRate = -5; joiningDate = $today } @(400)
Check 'A trade that workers use cannot be switched off' 'POST' "/api/worker-trades/$tradeId/deactivate" $A $null @(422)

# ------------------------------------------------------------ 7. tasks

Section '7. Tasks: admin gives, manager splits among workers'
$main = Step 'Admin creates a main task for manager 1' 'POST' '/api/tasks' $A @{ projectId = $projA; title = "Slab work $run"; description = 'Slab for the 3rd floor'; priority = 'High'; startDate = $today; dueDate = $nextMonth; assigneeUserId = $m1Id } @(201)
$mainId = [long]$main.Json.id
Check 'Manager 1 lists his tasks' 'GET' '/api/tasks?pageSize=50' $M $null @(200)
Check 'Manager 1 gets his task summary' 'GET' '/api/tasks/summary' $M $null @(200)
$opt = Step 'Manager 1 asks who he can assign' 'GET' "/api/tasks/assignee-options?projectId=$projA" $M $null @(200)
$optWorkers = @(AsList $opt.Json.workers | ForEach-Object { [long]$_.id })
Assert 'The worker list contains worker 1 and 2, and no managers' (($optWorkers -contains $w1Id) -and ($optWorkers -contains $w2Id) -and (@(AsList $opt.Json.managers).Count -eq 0))
Check 'Manager 1 opens his task' 'GET' "/api/tasks/$mainId" $M $null @(200)
Check 'Manager cannot create a MAIN task' 'POST' '/api/tasks' $M @{ projectId = $projA; title = 'Not allowed'; priority = 'Low'; dueDate = $nextMonth; assigneeUserId = $m1Id } @(403)
$s1 = Step 'Manager 1 creates sub-task 1 for worker 1' 'POST' '/api/tasks' $M @{ projectId = $projA; parentTaskId = $mainId; title = 'Shuttering'; priority = 'Medium'; dueDate = $nextWeek; assigneeWorkerId = $w1Id } @(201)
$s1Id = [long]$s1.Json.id
Check 'A sub-task due after its main task is refused' 'POST' '/api/tasks' $M @{ projectId = $projA; parentTaskId = $mainId; title = 'Too late'; priority = 'Low'; dueDate = $nextYear; assigneeWorkerId = $w1Id } @(422)
Check 'A sub-task cannot go to a manager' 'POST' '/api/tasks' $M @{ projectId = $projA; parentTaskId = $mainId; title = 'To a manager'; priority = 'Low'; dueDate = $nextWeek; assigneeUserId = $m2Id } @(422)
$s2 = Step 'Manager 1 creates sub-task 2 for worker 2' 'POST' '/api/tasks' $M @{ projectId = $projA; parentTaskId = $mainId; title = 'Bar bending'; priority = 'Medium'; dueDate = $nextWeek; assigneeWorkerId = $w2Id } @(201)
$s2Id = [long]$s2.Json.id
$subs = Step 'Manager 1 lists the sub-tasks' 'GET' "/api/tasks/$mainId/subtasks" $M $null @(200)
Assert 'The main task has 2 sub-tasks' (@(AsList $subs.Json).Count -eq 2)

$mg = Step 'Admin opens the main task' 'GET' "/api/tasks/$mainId" $A $null @(200)
Check 'Admin updates the main task' 'PUT' "/api/tasks/$mainId" $A @{ title = "Slab work $run (updated)"; description = 'Updated'; priority = 'Critical'; startDate = $today; dueDate = $nextMonth; assigneeUserId = $m1Id; rowVersion = $mg.Json.rowVersion } @(200)
Check 'Sub-task 1 progress 50' 'POST' "/api/tasks/$s1Id/progress" $M @{ progressPercent = 50 } @(200)
$mg = Step 'Admin opens the main task again' 'GET' "/api/tasks/$mainId" $A $null @(200)
Assert 'Main task progress is the average of its sub-tasks (25) and it has started' (($mg.Json.progressPercent -eq 25) -and ($mg.Json.status -eq 'InProgress'))
Check 'Main task progress cannot be set by hand' 'POST' "/api/tasks/$mainId/progress" $M @{ progressPercent = 10 } @(422)
Check 'Progress 101 is refused' 'POST' "/api/tasks/$s1Id/progress" $M @{ progressPercent = 101 } @(400)
Check 'Sub-task 1 progress 100' 'POST' "/api/tasks/$s1Id/progress" $M @{ progressPercent = 100 } @(200)
Check 'Sub-task 2 progress 100' 'POST' "/api/tasks/$s2Id/progress" $M @{ progressPercent = 100 } @(200)
Check 'Sub-task 1 goes for review' 'POST' "/api/tasks/$s1Id/status" $M @{ status = 'UnderReview' } @(200)
Check 'Sub-task 1 completes' 'POST' "/api/tasks/$s1Id/status" $M @{ status = 'Completed' } @(200)
Check 'Sub-task 2 goes for review' 'POST' "/api/tasks/$s2Id/status" $M @{ status = 'UnderReview' } @(200)
Check 'Sub-task 2 completes' 'POST' "/api/tasks/$s2Id/status" $M @{ status = 'Completed' } @(200)
Check 'Manager sends the main task for review' 'POST' "/api/tasks/$mainId/status" $M @{ status = 'UnderReview' } @(200)
Check 'Manager cannot complete a main task' 'POST' "/api/tasks/$mainId/status" $M @{ status = 'Completed' } @(403)
Check 'Admin approves and completes the main task' 'POST' "/api/tasks/$mainId/status" $A @{ status = 'Completed' } @(200)
$rm = Step 'Admin creates a task to remove' 'POST' '/api/tasks' $A @{ projectId = $projA; title = "Remove me $run"; priority = 'Low'; dueDate = $nextMonth; assigneeUserId = $m1Id } @(201)
$rmId = [long]$rm.Json.id
Check 'Admin removes it' 'DELETE' "/api/tasks/$rmId" $A $null @(204)
Check 'The removed task is gone' 'GET' "/api/tasks/$rmId" $A $null @(404)
Check 'Admin lists completed main tasks' 'GET' '/api/tasks?status=Completed&topLevel=true&sortBy=due' $A $null @(200)
Check 'Manager 2 cannot open manager 1''s task' 'GET' "/api/tasks/$mainId" $M2 $null @(404)

# ------------------------------------------------------------ 8. attendance

Section '8. Attendance'
$ds = Step 'Manager 1 opens the day sheet for today' 'GET' "/api/attendance/day-sheet?projectId=$projA&date=$today" $M $null @(200)
Assert 'The day sheet lists the 2 workers and allows marking' ((@(AsList $ds.Json.rows).Count -eq 2) -and ($ds.Json.canMark -eq $true))
$bulk = Step 'Manager 1 marks the whole day in one go' 'POST' '/api/attendance/bulk' $M @{ projectId = $projA; attendanceDate = $today; entries = @(@{ workerId = $w1Id; status = 'Present'; hoursWorked = 8; overtimeHours = 0; remarks = $null }, @{ workerId = $w2Id; status = 'HalfDay'; hoursWorked = 4; overtimeHours = 0; remarks = 'Left early' }) } @(201)
Assert 'Two attendance records were created' ($bulk.Json.created -eq 2)
Check 'Marking the same day again is refused' 'POST' '/api/attendance/bulk' $M @{ projectId = $projA; attendanceDate = $today; entries = @(@{ workerId = $w1Id; status = 'Present'; hoursWorked = 8; overtimeHours = 0 }) } @(400)
Check 'Manager marks worker 1 for yesterday' 'POST' '/api/attendance' $M @{ projectId = $projA; workerId = $w1Id; attendanceDate = $yesterday; status = 'Present'; hoursWorked = 8; overtimeHours = 0; remarks = 'Marked by the check script' } @(201)
Check 'Manager marks overtime for worker 2 yesterday' 'POST' '/api/attendance' $M @{ projectId = $projA; workerId = $w2Id; attendanceDate = $yesterday; status = 'Overtime'; hoursWorked = 10; overtimeHours = 2 } @(201)
Check 'Marking worker 1 for yesterday twice is refused' 'POST' '/api/attendance' $M @{ projectId = $projA; workerId = $w1Id; attendanceDate = $yesterday; status = 'Present'; hoursWorked = 8; overtimeHours = 0 } @(409)

$al = Step 'Manager 1 lists the attendance records' 'GET' "/api/attendance?projectId=$projA&from=$lastWeek&to=$today&pageSize=50" $M $null @(200)
Assert 'There are 4 records (2 today, 2 yesterday)' ($al.Json.totalCount -eq 4)
$rec = @(AsList $al.Json.items) | Where-Object { ([long]$_.workerId -eq $w1Id) -and ((D $_.attendanceDate) -eq $yesterday) } | Select-Object -First 1
$recId = [long]$rec.id
$oldRv = [string]$rec.rowVersion
Check 'Manager opens one record' 'GET' "/api/attendance/$recId" $M $null @(200)
Check 'Manager corrects the record with a reason' 'PUT' "/api/attendance/$recId" $M @{ status = 'HalfDay'; hoursWorked = 4; overtimeHours = 0; remarks = 'Corrected'; reason = 'Worker left early, supervisor confirmed'; rowVersion = $oldRv } @(200)
Check 'Correcting with the old version is refused' 'PUT' "/api/attendance/$recId" $M @{ status = 'Absent'; hoursWorked = $null; overtimeHours = 0; remarks = $null; reason = 'Testing the stale version check'; rowVersion = $oldRv } @(409)
$cor = Step 'Manager reads the correction history' 'GET' "/api/attendance/$recId/corrections" $M $null @(200)
Assert 'The history keeps the old and new values' ((@(AsList $cor.Json).Count -eq 1) -and ($cor.Json[0].oldStatus -eq 'Present') -and ($cor.Json[0].newStatus -eq 'HalfDay'))
$sum = Step 'Manager reads the monthly summary' 'GET' "/api/attendance/summary?projectId=$projA&from=$monthStart&to=$today" $M $null @(200)
Assert 'Summary: 2 workers and 3 worked days in total' ((@(AsList $sum.Json.rows).Count -eq 2) -and ($sum.Json.totals.workedDays -eq 3))
$csv = Step 'Manager downloads the summary as CSV' 'GET' "/api/attendance/summary/export?projectId=$projA&from=$monthStart&to=$today" $M $null @(200)
Assert 'The CSV has its header row' ($csv.Raw -like '*Worker code*')
Check 'Admin lists all attendance' 'GET' '/api/attendance?pageSize=50&sortBy=date&sortDir=desc' $A $null @(200)
Check 'A future date is refused' 'POST' '/api/attendance' $M @{ projectId = $projA; workerId = $w1Id; attendanceDate = $tomorrow; status = 'Present'; hoursWorked = 8; overtimeHours = 0 } @(400)
Check 'Absent with hours is refused' 'POST' '/api/attendance' $M @{ projectId = $projA; workerId = $w1Id; attendanceDate = $today; status = 'Absent'; hoursWorked = 8; overtimeHours = 0 } @(400)
Check '25 hours in a day is refused' 'POST' '/api/attendance' $M @{ projectId = $projA; workerId = $w1Id; attendanceDate = $today; status = 'Present'; hoursWorked = 25; overtimeHours = 0 } @(400)
Check 'Overtime status without overtime hours is refused' 'POST' '/api/attendance' $M @{ projectId = $projA; workerId = $w1Id; attendanceDate = $today; status = 'Overtime'; hoursWorked = 10; overtimeHours = 0 } @(400)
Check 'A manager cannot enter an entry older than 7 days' 'POST' '/api/attendance' $M @{ projectId = $projA; workerId = $w1Id; attendanceDate = $monthAgo; status = 'Present'; hoursWorked = 8; overtimeHours = 0 } @(403)
Check 'A correction without a reason is refused' 'PUT' "/api/attendance/$recId" $M @{ status = 'Present'; hoursWorked = 8; overtimeHours = 0; reason = ''; rowVersion = $oldRv } @(400)
Check 'A summary longer than 92 days is refused' 'GET' "/api/attendance/summary?projectId=$projA&from=$monthAgo&to=$nextYear" $M $null @(400)
Check 'Manager 1 cannot open manager 2''s day sheet' 'GET' "/api/attendance/day-sheet?projectId=$projB&date=$today" $M $null @(404)
Check 'Manager 1 cannot mark attendance on manager 2''s project' 'POST' '/api/attendance' $M @{ projectId = $projB; workerId = $w1Id; attendanceDate = $today; status = 'Present'; hoursWorked = 8; overtimeHours = 0 } @(404)
Check 'Manager 1 cannot bulk-mark on manager 2''s project' 'POST' '/api/attendance/bulk' $M @{ projectId = $projB; attendanceDate = $today; entries = @(@{ workerId = $w1Id; status = 'Present'; hoursWorked = 8; overtimeHours = 0 }) } @(404)

# ------------------------------------------------------------ 9. subcontractors and contracts

Section '9. Subcontractors, contracts and variations'
$sub = Step 'Admin creates a subcontractor' 'POST' '/api/subcontractors' $A @{ name = "Check Builders $run"; contactPerson = 'R. Kumar'; phone = '9876500010'; email = 'office@check-builders.com'; gstNumber = '29ABCDE1234F1Z5'; panNumber = 'ABCDE1234F'; address = '12, Mount Road, Chennai' } @(201)
$subId = [long]$sub.Json.id
Check 'The same company name again is refused' 'POST' '/api/subcontractors' $A @{ name = "Check Builders $run" } @(409)
Check 'A bad GST and PAN are refused' 'POST' '/api/subcontractors' $A @{ name = "Bad Details $run"; gstNumber = '123'; panNumber = 'xyz' } @(400)
Check 'Admin opens the subcontractor' 'GET' "/api/subcontractors/$subId" $A $null @(200)
Check 'Admin updates the subcontractor' 'PUT' "/api/subcontractors/$subId" $A @{ name = "Check Builders $run"; contactPerson = 'R. Kumar'; phone = '9876500011'; email = 'office@check-builders.com'; gstNumber = '29ABCDE1234F1Z5'; panNumber = 'ABCDE1234F'; address = '12, Mount Road, Chennai' } @(200)
Check 'Manager can list subcontractors' 'GET' '/api/subcontractors' $M $null @(200)
Check 'Manager cannot create a subcontractor' 'POST' '/api/subcontractors' $M @{ name = "Not allowed $run" } @(403)

$ct = Step 'Admin creates a contract' 'POST' '/api/subcontract-contracts' $A @{ projectId = $projA; subcontractorId = $subId; scope = 'Waterproofing and tiling, floors 1 to 4'; contractValue = 1500000; retentionPercent = 5; startDate = $today; endDate = $nextMonth } @(201)
$ctId = [long]$ct.Json.id
Assert 'The contract starts as a draft with a generated number' (($ct.Json.status -eq 'Draft') -and ([string]$ct.Json.contractNumber -like 'SC-*'))
Check 'Manager 1 opens the contract of his project' 'GET' "/api/subcontract-contracts/$ctId" $M $null @(200)
Check 'Manager 1 lists the contracts of his project' 'GET' "/api/subcontract-contracts?projectId=$projA" $M $null @(200)
$cg = Step 'Admin opens the contract' 'GET' "/api/subcontract-contracts/$ctId" $A $null @(200)
$ctBody = @{ scope = 'Waterproofing and tiling, floors 1 to 4 (revised)'; contractValue = 1600000; retentionPercent = 5; startDate = $today; endDate = $nextMonth; rowVersion = $cg.Json.rowVersion }
Check 'Admin edits the draft' 'PUT' "/api/subcontract-contracts/$ctId" $A $ctBody @(200)
Check 'Manager cannot edit the contract' 'PUT' "/api/subcontract-contracts/$ctId" $M $ctBody @(403)
Check 'Completion cannot be updated on a draft' 'POST' "/api/subcontract-contracts/$ctId/progress" $M @{ completionPercent = 10; rowVersion = $cg.Json.rowVersion } @(422)
Check 'Admin activates the contract' 'POST' "/api/subcontract-contracts/$ctId/status" $A @{ status = 'Active' } @(200)
Check 'A company with an open contract cannot be switched off' 'POST' "/api/subcontractors/$subId/deactivate" $A $null @(422)
Check 'An active contract cannot be edited' 'PUT' "/api/subcontract-contracts/$ctId" $A $ctBody @(422)
$cg = Step 'Manager 1 opens the contract again' 'GET' "/api/subcontract-contracts/$ctId" $M $null @(200)
Check 'Manager reports 40% completion' 'POST' "/api/subcontract-contracts/$ctId/progress" $M @{ completionPercent = 40; rowVersion = $cg.Json.rowVersion } @(200)
Check 'Completion over 100 is refused' 'POST' "/api/subcontract-contracts/$ctId/progress" $M @{ completionPercent = 101; rowVersion = $cg.Json.rowVersion } @(400)
$v1 = Step 'Manager proposes a variation of +1,50,000' 'POST' "/api/subcontract-contracts/$ctId/variations" $M @{ description = 'Extra waterproofing on the terrace'; amount = 150000 } @(201)
$v1Id = [long]$v1.Json.id
Check 'Manager cannot approve a variation' 'POST' "/api/subcontract-contracts/$ctId/variations/$v1Id/approve" $M @{ note = 'not allowed' } @(403)
Check 'Admin approves the variation' 'POST' "/api/subcontract-contracts/$ctId/variations/$v1Id/approve" $A @{ note = 'Approved after the site visit' } @(200)
Check 'Approving it again is refused' 'POST' "/api/subcontract-contracts/$ctId/variations/$v1Id/approve" $A @{ note = 'again' } @(422)
$v2 = Step 'Manager proposes a reduction of 50,000' 'POST' "/api/subcontract-contracts/$ctId/variations" $M @{ description = 'Skip the staircase tiling'; amount = -50000 } @(201)
$v2Id = [long]$v2.Json.id
Check 'Rejecting without a reason is refused' 'POST' "/api/subcontract-contracts/$ctId/variations/$v2Id/reject" $A @{ note = '' } @(400)
Check 'Admin rejects with a reason' 'POST' "/api/subcontract-contracts/$ctId/variations/$v2Id/reject" $A @{ note = 'Tiling is still needed there' } @(200)
Check 'A variation that wipes out the contract value is refused' 'POST' "/api/subcontract-contracts/$ctId/variations" $M @{ description = 'Impossible reduction'; amount = -99999999 } @(422)
$vl = Step 'Manager lists the variations' 'GET' "/api/subcontract-contracts/$ctId/variations" $M $null @(200)
Assert 'There are 2 variations (one approved, one rejected)' ((@(AsList $vl.Json).Count -eq 2))
$cg = Step 'Manager opens the contract (current value)' 'GET' "/api/subcontract-contracts/$ctId" $M $null @(200)
Assert 'Current value = original + approved variations (16,00,000 + 1,50,000)' (($cg.Json.approvedVariations -eq 150000) -and ($cg.Json.currentValue -eq 1750000) -and ($cg.Json.contractValue -eq 1600000))
Check 'Completing at 40% is refused' 'POST' "/api/subcontract-contracts/$ctId/status" $A @{ status = 'Completed' } @(422)
Check 'Manager reports 100% completion' 'POST' "/api/subcontract-contracts/$ctId/progress" $M @{ completionPercent = 100; rowVersion = $cg.Json.rowVersion } @(200)
Check 'Admin completes the contract' 'POST' "/api/subcontract-contracts/$ctId/status" $A @{ status = 'Completed' } @(200)
Check 'Manager 2 cannot open manager 1''s contract' 'GET' "/api/subcontract-contracts/$ctId" $M2 $null @(404)
Check 'Manager 2 cannot see its variations' 'GET' "/api/subcontract-contracts/$ctId/variations" $M2 $null @(404)
Check 'Manager cannot create a contract' 'POST' '/api/subcontract-contracts' $M @{ projectId = $projA; subcontractorId = $subId; scope = 'x'; contractValue = 1000; retentionPercent = 0; startDate = $today; endDate = $nextMonth } @(403)
Check 'A contract that ends before it starts is refused' 'POST' '/api/subcontract-contracts' $A @{ projectId = $projA; subcontractorId = $subId; scope = 'Bad dates'; contractValue = 1000; retentionPercent = 5; startDate = $nextMonth; endDate = $today } @(400)
Check 'A contract with value 0 and retention 150 is refused' 'POST' '/api/subcontract-contracts' $A @{ projectId = $projA; subcontractorId = $subId; scope = 'Bad numbers'; contractValue = 0; retentionPercent = 150; startDate = $today; endDate = $nextMonth } @(400)
Check 'Admin lists the completed contracts' 'GET' '/api/subcontract-contracts?status=Completed&sortBy=value&sortDir=desc' $A $null @(200)

# ------------------------------------------------------------ 10. site reports

Section '10. Site reports'
$sg = Step 'Manager asks for the workforce suggestion' 'GET' "/api/site-reports/workforce-suggestion?projectId=$projA&date=$today" $M $null @(200)
Assert 'The suggestion comes from attendance (2 assigned, 2 marked, 2 on site)' (($sg.Json.assignedWorkers -eq 2) -and ($sg.Json.markedWorkers -eq 2) -and ($sg.Json.workersOnSite -eq 2))
$rp = Step 'Manager writes a draft report for today' 'POST' '/api/site-reports' $M @{ projectId = $projA; reportDate = $today; weatherCondition = 'Clear'; workCompleted = 'Shuttering and bar bending for the 3rd floor slab'; workforceCount = 2; delays = $null; safetyIssues = $null; nextDayPlan = 'Pour the slab' } @(201)
$rpId = [long]$rp.Json.id
Assert 'The report starts as a draft' ($rp.Json.status -eq 'Draft')
Check 'A second report for the same day is refused' 'POST' '/api/site-reports' $M @{ projectId = $projA; reportDate = $today; workCompleted = 'Duplicate'; workforceCount = 1 } @(409)
$rg = Step 'Manager opens the draft' 'GET' "/api/site-reports/$rpId" $M $null @(200)
$reportBody = @{ weatherCondition = 'Cloudy'; workCompleted = 'Shuttering and bar bending for the 3rd floor slab'; workforceCount = 2; delays = 'Rain stopped work for 2 hours'; safetyIssues = $null; nextDayPlan = 'Pour the slab'; rowVersion = $rg.Json.rowVersion }
Check 'Manager edits the draft' 'PUT' "/api/site-reports/$rpId" $M $reportBody @(200)
$sb = Step 'Manager submits the report' 'POST' "/api/site-reports/$rpId/submit" $M $null @(200)
Assert 'The report is now submitted' ($sb.Json.status -eq 'Submitted')
Check 'A submitted report cannot be edited' 'PUT' "/api/site-reports/$rpId" $M $reportBody @(422)
Check 'Manager cannot review a report' 'POST' "/api/site-reports/$rpId/review" $M @{ note = 'not allowed' } @(403)
Check 'Returning without a note is refused' 'POST' "/api/site-reports/$rpId/return" $A @{ note = '' } @(400)
$rt = Step 'Admin returns the report with a note' 'POST' "/api/site-reports/$rpId/return" $A @{ note = 'Add the exact slab area' } @(200)
Assert 'The report is now returned' ($rt.Json.status -eq 'Returned')
$rg = Step 'Manager opens the returned report' 'GET' "/api/site-reports/$rpId" $M $null @(200)
$reportBody2 = @{ weatherCondition = 'Cloudy'; workCompleted = 'Shuttering and bar bending for the 3rd floor slab, 180 sq m'; workforceCount = 2; delays = 'Rain stopped work for 2 hours'; safetyIssues = $null; nextDayPlan = 'Pour the slab'; rowVersion = $rg.Json.rowVersion }
Check 'Manager fixes the returned report' 'PUT' "/api/site-reports/$rpId" $M $reportBody2 @(200)
Check 'Manager submits it again' 'POST' "/api/site-reports/$rpId/submit" $M $null @(200)
$rv2 = Step 'Admin reviews the report' 'POST' "/api/site-reports/$rpId/review" $A @{ note = 'Good report' } @(200)
Assert 'The report is now reviewed' ($rv2.Json.status -eq 'Reviewed')
Check 'Reviewing it again is refused' 'POST' "/api/site-reports/$rpId/review" $A @{ note = 'again' } @(422)
$ev = Step 'Anyone can read the timeline' 'GET' "/api/site-reports/$rpId/events" $M $null @(200)
Assert 'The timeline has 4 steps (submitted, returned, submitted, reviewed)' (@(AsList $ev.Json).Count -eq 4)
Check 'A reviewed report cannot be discarded' 'DELETE' "/api/site-reports/$rpId" $M $null @(422)
$dr = Step 'Manager writes a draft for yesterday' 'POST' '/api/site-reports' $M @{ projectId = $projA; reportDate = $yesterday; workCompleted = 'Draft to be discarded'; workforceCount = 1 } @(201)
$drId = [long]$dr.Json.id
Check 'Manager discards the draft' 'DELETE' "/api/site-reports/$drId" $M $null @(204)
Check 'The discarded draft is gone' 'GET' "/api/site-reports/$drId" $M $null @(404)
Check 'A report for a future date is refused' 'POST' '/api/site-reports' $M @{ projectId = $projA; reportDate = $tomorrow; workCompleted = 'Future'; workforceCount = 1 } @(400)
Check 'A manager cannot report for a date older than 7 days' 'POST' '/api/site-reports' $M @{ projectId = $projA; reportDate = $monthAgo; workCompleted = 'Too old'; workforceCount = 1 } @(403)
Check 'An empty report is refused' 'POST' '/api/site-reports' $M @{ projectId = $projA; reportDate = $twoDaysAgoPlaceholder; workCompleted = ''; workforceCount = -1 } @(400)
Check 'An unknown weather value is refused' 'POST' '/api/site-reports' $M @{ projectId = $projA; reportDate = $yesterday; weatherCondition = 'Snow'; workCompleted = 'x'; workforceCount = 1 } @(400)
Check 'Manager 2 cannot open manager 1''s report' 'GET' "/api/site-reports/$rpId" $M2 $null @(404)
Check 'Manager 2 cannot report on manager 1''s project' 'POST' '/api/site-reports' $M2 @{ projectId = $projA; reportDate = $today; workCompleted = 'Not mine'; workforceCount = 1 } @(404)
Check 'Admin lists all reports' 'GET' '/api/site-reports?pageSize=50' $A $null @(200)
Check 'Manager lists only his own reports' 'GET' '/api/site-reports?mine=true' $M $null @(200)

# ------------------------------------------------------------ 10b. materials and stock

function Qty([string]$Token, [long]$MaterialId, [long]$LocationId) {
    $r = Api 'GET' "/api/stock-balances?materialId=$MaterialId&locationId=$LocationId" $Token $null
    $item = @(AsList $r.Json.items) | Select-Object -First 1
    if ($item) { return [decimal]$item.quantity }
    return [decimal]0
}

Section '10b. Materials, stock and the stock ledger'

$ul = Step 'Admin lists the units' 'GET' '/api/units' $A $null @(200)
$unitBag = @(AsList $ul.Json) | Where-Object { $_.code -eq 'bag' } | Select-Object -First 1
$unitKg = @(AsList $ul.Json) | Where-Object { $_.code -eq 'kg' } | Select-Object -First 1
Assert 'The standard units exist (bag and kg)' (($null -ne $unitBag) -and ($null -ne $unitKg))
$cl = Step 'Admin lists the material categories' 'GET' '/api/material-categories' $A $null @(200)
$catId = [long](@(AsList $cl.Json))[0].id
$ll = Step 'Admin lists the stores' 'GET' '/api/inventory-locations' $A $null @(200)
$wh = @(AsList $ll.Json) | Where-Object { $_.locationType -eq 'Warehouse' } | Select-Object -First 1
Assert 'A warehouse exists' ($null -ne $wh)
$whId = [long]$wh.id

Check 'Admin creates a unit' 'POST' '/api/units' $A @{ code = "u$($run.Substring(4))"; name = "Check Unit $run"; decimalPlaces = 1 } @(201)
Check 'A bad unit is refused' 'POST' '/api/units' $A @{ code = 'toolongunitcode'; name = ''; decimalPlaces = 9 } @(400)
Check 'Admin creates a category' 'POST' '/api/material-categories' $A @{ name = "Check Category $run" } @(201)
Check 'The same category again is refused' 'POST' '/api/material-categories' $A @{ name = "Check Category $run" } @(409)
Check 'Manager cannot create a unit' 'POST' '/api/units' $M @{ code = 'zz'; name = 'Not allowed'; decimalPlaces = 0 } @(403)

$sa = Step 'Admin creates a store for project A' 'POST' '/api/inventory-locations' $A @{ name = "Site Store A $run"; locationType = 'ProjectSite'; projectId = $projA } @(201)
$siteAId = [long]$sa.Json.id
$sb = Step 'Admin creates a store for project B' 'POST' '/api/inventory-locations' $A @{ name = "Site Store B $run"; locationType = 'ProjectSite'; projectId = $projB } @(201)
$siteBId = [long]$sb.Json.id
Check 'A project store without a project is refused' 'POST' '/api/inventory-locations' $A @{ name = "No Project $run"; locationType = 'ProjectSite' } @(400)
Check 'The same store name again is refused' 'POST' '/api/inventory-locations' $A @{ name = "Site Store A $run"; locationType = 'ProjectSite'; projectId = $projA } @(409)
Check 'Manager cannot create a store' 'POST' '/api/inventory-locations' $M @{ name = "Not allowed $run"; locationType = 'ProjectSite'; projectId = $projA } @(403)
$ml = Step 'Manager 1 lists the stores' 'GET' '/api/inventory-locations' $M $null @(200)
$mlIds = @(AsList $ml.Json | ForEach-Object { [long]$_.id })
Assert 'Manager 1 sees the warehouse and his own store, NOT manager 2''s store' (($mlIds -contains $whId) -and ($mlIds -contains $siteAId) -and ($mlIds -notcontains $siteBId))

$mat = Step 'Admin creates a material (cement, in bags)' 'POST' '/api/materials' $A @{ name = "Check Cement $run"; categoryId = $catId; unitId = [long]$unitBag.id; standardUnitCost = 410; minimumStock = 50; description = 'Created by the check script' } @(201)
$matId = [long]$mat.Json.material.id
Assert 'The material code is generated' ([string]$mat.Json.material.materialCode -like 'MAT-*')
Check 'The same material name again is refused' 'POST' '/api/materials' $A @{ name = "Check Cement $run"; categoryId = $catId; unitId = [long]$unitBag.id; standardUnitCost = 1; minimumStock = 0 } @(409)
Check 'Bad material input is refused' 'POST' '/api/materials' $A @{ name = ''; categoryId = 0; unitId = 0; standardUnitCost = -1; minimumStock = -1 } @(400)
Check 'Manager cannot create a material' 'POST' '/api/materials' $M @{ name = "Not allowed $run"; categoryId = $catId; unitId = [long]$unitBag.id; standardUnitCost = 1; minimumStock = 0 } @(403)
$steel = Step 'Admin creates a second material (steel, in kg)' 'POST' '/api/materials' $A @{ name = "Check Steel $run"; categoryId = $catId; unitId = [long]$unitKg.id; standardUnitCost = 62; minimumStock = 1000 } @(201)
$steelId = [long]$steel.Json.material.id

# ---- receipt, and the safe retry ----
$key = [guid]::NewGuid().ToString()
$rc = Step 'Admin receives 100 bags into the warehouse' 'POST' '/api/stock-movements' $A @{ movementType = 'Receipt'; materialId = $matId; destinationLocationId = $whId; quantity = 100; transactionDate = $today; reference = "Challan $run"; idempotencyKey = $key } @(201)
$rc2 = Step 'Sending the same request key again posts nothing new' 'POST' '/api/stock-movements' $A @{ movementType = 'Receipt'; materialId = $matId; destinationLocationId = $whId; quantity = 100; transactionDate = $today; reference = "Challan $run"; idempotencyKey = $key } @(200)
Assert 'The retry returns the same movement' ($rc2.Json.id -eq $rc.Json.id)
Assert 'The warehouse holds exactly 100 bags (not 200)' ((Qty $A $matId $whId) -eq 100)

# ---- rules that must refuse ----
Check 'Issuing more than the warehouse holds is refused' 'POST' '/api/stock-movements' $A @{ movementType = 'Issue'; materialId = $matId; sourceLocationId = $whId; projectId = $projA; quantity = 200; transactionDate = $today } @(422)
Check 'Half a bag is refused (bags have no decimals)' 'POST' '/api/stock-movements' $A @{ movementType = 'Receipt'; materialId = $matId; destinationLocationId = $whId; quantity = 2.5; transactionDate = $today } @(422)
Check 'A movement dated in the future is refused' 'POST' '/api/stock-movements' $A @{ movementType = 'Receipt'; materialId = $matId; destinationLocationId = $whId; quantity = 1; transactionDate = $tomorrow } @(400)
Check 'A receipt that names a source location is refused' 'POST' '/api/stock-movements' $A @{ movementType = 'Receipt'; materialId = $matId; sourceLocationId = $whId; destinationLocationId = $siteAId; quantity = 1; transactionDate = $today } @(400)
Check 'A transfer to the same store is refused' 'POST' '/api/stock-movements' $A @{ movementType = 'Transfer'; materialId = $matId; sourceLocationId = $whId; destinationLocationId = $whId; quantity = 1; transactionDate = $today } @(400)
Check 'An issue with no project is refused' 'POST' '/api/stock-movements' $A @{ movementType = 'Issue'; materialId = $matId; sourceLocationId = $whId; quantity = 1; transactionDate = $today } @(422)
Check 'A stock count cannot be posted as an ordinary movement' 'POST' '/api/stock-movements' $A @{ movementType = 'StockCount'; materialId = $matId; destinationLocationId = $whId; quantity = 1; transactionDate = $today } @(400)

# ---- the manager works through his own store ----
$t1 = Step 'Manager moves 40 bags from the warehouse to his store' 'POST' '/api/stock-movements' $M @{ movementType = 'Transfer'; materialId = $matId; sourceLocationId = $whId; destinationLocationId = $siteAId; quantity = 40; transactionDate = $today; reason = 'For the slab' } @(201)
Assert 'Warehouse 60 and store A 40' (((Qty $A $matId $whId) -eq 60) -and ((Qty $A $matId $siteAId) -eq 40))
Check 'Manager cannot move stock to another manager''s store (it does not exist for him)' 'POST' '/api/stock-movements' $M @{ movementType = 'Transfer'; materialId = $matId; sourceLocationId = $siteAId; destinationLocationId = $siteBId; quantity = 5; transactionDate = $today } @(404)
Check 'Manager cannot receive stock into the warehouse' 'POST' '/api/stock-movements' $M @{ movementType = 'Receipt'; materialId = $matId; destinationLocationId = $whId; quantity = 5; transactionDate = $today } @(403)
$iss = Step 'Manager issues 15 bags from his store to his project' 'POST' '/api/stock-movements' $M @{ movementType = 'Issue'; materialId = $matId; sourceLocationId = $siteAId; projectId = $projA; quantity = 15; transactionDate = $today; reference = 'Slab pour' } @(201)
$issId = [long]$iss.Json.id
Assert 'Store A holds 25' ((Qty $A $matId $siteAId) -eq 25)
Check 'Manager issuing more than his store holds is refused' 'POST' '/api/stock-movements' $M @{ movementType = 'Issue'; materialId = $matId; sourceLocationId = $siteAId; projectId = $projA; quantity = 100; transactionDate = $today } @(422)
Check 'Manager issues to a project that is not his: not found' 'POST' '/api/stock-movements' $M @{ movementType = 'Issue'; materialId = $matId; sourceLocationId = $siteAId; projectId = $projB; quantity = 1; transactionDate = $today } @(404)
Check 'Manager returns 5 unused bags to his store' 'POST' '/api/stock-movements' $M @{ movementType = 'Return'; materialId = $matId; destinationLocationId = $siteAId; quantity = 5; transactionDate = $today; reason = 'Unused bags' } @(201)
Assert 'Store A holds 30' ((Qty $A $matId $siteAId) -eq 30)
Check 'Manager cannot post an adjustment' 'POST' '/api/stock-movements' $M @{ movementType = 'Adjustment'; materialId = $matId; sourceLocationId = $siteAId; quantity = 1; transactionDate = $today; reason = 'Not allowed' } @(403)
Check 'Manager cannot post a stock count' 'POST' '/api/stock-counts' $M @{ materialId = $matId; locationId = $siteAId; countedQuantity = 30 } @(403)
Check 'Manager cannot reverse a movement' 'POST' "/api/stock-movements/$issId/reverse" $M @{ reason = 'Not allowed to do this' } @(403)

# ---- admin: adjustment, count, reversal ----
Check 'An adjustment without a reason is refused' 'POST' '/api/stock-movements' $A @{ movementType = 'Adjustment'; materialId = $matId; sourceLocationId = $siteAId; quantity = 2; transactionDate = $today } @(400)
Check 'Admin writes off 2 bags (shortage adjustment)' 'POST' '/api/stock-movements' $A @{ movementType = 'Adjustment'; materialId = $matId; sourceLocationId = $siteAId; quantity = 2; transactionDate = $today; reason = 'Bags damaged by rain' } @(201)
Assert 'Store A holds 28' ((Qty $A $matId $siteAId) -eq 28)
$c0 = Step 'A stock count that matches the system posts nothing' 'POST' '/api/stock-counts' $A @{ materialId = $matId; locationId = $siteAId; countedQuantity = 28 } @(200)
Assert 'The count reports no difference' ($c0.Json.noDifference -eq $true)
$c1 = Step 'A stock count of 30 posts a surplus of 2' 'POST' '/api/stock-counts' $A @{ materialId = $matId; locationId = $siteAId; countedQuantity = 30; reason = 'Monthly count' } @(201)
Assert 'The count remembers the system and counted values' (($c1.Json.systemQuantity -eq 28) -and ($c1.Json.countedQuantity -eq 30))
Assert 'Store A holds 30 again' ((Qty $A $matId $siteAId) -eq 30)
Check 'A reversal without a reason is refused' 'POST' "/api/stock-movements/$issId/reverse" $A @{ reason = '' } @(400)
$rev = Step 'Admin reverses the issue of 15 bags' 'POST' "/api/stock-movements/$issId/reverse" $A @{ reason = 'Issued to the wrong pour' } @(201)
$revId = [long]$rev.Json.id
Assert 'The bags are back: store A holds 45' ((Qty $A $matId $siteAId) -eq 45)
Check 'Reversing the same movement twice is refused' 'POST' "/api/stock-movements/$issId/reverse" $A @{ reason = 'Trying a second time' } @(409)
Check 'A reversal cannot be reversed' 'POST' "/api/stock-movements/$revId/reverse" $A @{ reason = 'Reverse the reversal' } @(422)
$rcId = [long]$rc.Json.id
Check 'Reversing the warehouse receipt is refused (the bags are not there any more)' 'POST' "/api/stock-movements/$rcId/reverse" $A @{ reason = 'Delivery was cancelled' } @(422)
Assert 'The warehouse still holds 60' ((Qty $A $matId $whId) -eq 60)

# ---- who sees what ----
Check 'Admin receives 10 bags straight into store B' 'POST' '/api/stock-movements' $A @{ movementType = 'Receipt'; materialId = $matId; destinationLocationId = $siteBId; quantity = 10; transactionDate = $today; reference = 'Direct delivery' } @(201)
$mb = Step 'Manager 1 lists the stock balances' 'GET' "/api/stock-balances?materialId=$matId" $M $null @(200)
$mbLocs = @(AsList $mb.Json.items | ForEach-Object { [long]$_.locationId })
Assert 'Manager 1 sees the warehouse and store A, NOT store B' (($mbLocs -contains $whId) -and ($mbLocs -contains $siteAId) -and ($mbLocs -notcontains $siteBId))
$mm = Step 'Manager 1 lists the stock movements' 'GET' "/api/stock-movements?materialId=$matId&pageSize=100" $M $null @(200)
$touchedB = @(AsList $mm.Json.items) | Where-Object { ([long]$_.destinationLocationId -eq $siteBId) -or ([long]$_.sourceLocationId -eq $siteBId) }
Assert 'Manager 1 sees no movement of store B' (@($touchedB).Count -eq 0)
Check 'Manager 2 cannot open a movement of manager 1''s store' 'GET' "/api/stock-movements/$issId" $M2 $null @(404)
Check 'Manager 1 can open his own movement' 'GET' "/api/stock-movements/$issId" $M $null @(200)
Check 'Manager 1 cannot filter the balances by manager 2''s project' 'GET' "/api/stock-balances?projectId=$projB" $M $null @(404)
Check 'Admin lists all movements' 'GET' '/api/stock-movements?pageSize=100&sortBy=date' $A $null @(200)

# ---- low stock ----
Check 'Admin receives 10 kg of steel' 'POST' '/api/stock-movements' $A @{ movementType = 'Receipt'; materialId = $steelId; destinationLocationId = $whId; quantity = 10; transactionDate = $today } @(201)
$low = Step 'Admin reads the low-stock list' 'GET' '/api/materials/low-stock' $A $null @(200)
$lowIds = @(AsList $low.Json | ForEach-Object { [long]$_.materialId })
Assert 'Steel (10 of a minimum 1000) is low, cement (115 of a minimum 50) is not' (($lowIds -contains $steelId) -and ($lowIds -notcontains $matId))
Check 'Manager can read the low-stock list' 'GET' '/api/materials/low-stock' $M $null @(200)

# ---- material and store rules ----
$mg = Step 'Admin opens the cement material' 'GET' "/api/materials/$matId" $A $null @(200)
Assert 'Total stock is 115 (60 + 45 + 10)' ($mg.Json.material.totalStock -eq 115)
Check 'The unit of a material with movements cannot change' 'PUT' "/api/materials/$matId" $A @{ name = "Check Cement $run"; categoryId = $catId; unitId = [long]$unitKg.id; standardUnitCost = 410; minimumStock = 50; rowVersion = $mg.Json.material.rowVersion } @(422)
Check 'Admin updates the material cost' 'PUT' "/api/materials/$matId" $A @{ name = "Check Cement $run"; categoryId = $catId; unitId = [long]$unitBag.id; standardUnitCost = 415; minimumStock = 50; description = 'Cost updated'; rowVersion = $mg.Json.material.rowVersion } @(200)
Check 'Updating with the old version is refused (two people editing)' 'PUT' "/api/materials/$matId" $A @{ name = "Check Cement $run"; categoryId = $catId; unitId = [long]$unitBag.id; standardUnitCost = 420; minimumStock = 50; rowVersion = $mg.Json.material.rowVersion } @(409)
Check 'A material that holds stock cannot be switched off' 'POST' "/api/materials/$matId/deactivate" $A $null @(422)
Check 'A store that holds stock cannot be switched off' 'POST' "/api/inventory-locations/$whId/deactivate" $A $null @(422)
Check 'The unit of a unit in use cannot change its decimals' 'PUT' "/api/units/$([long]$unitBag.id)" $A @{ code = 'bag'; name = 'Bag'; decimalPlaces = 2 } @(422)
Check 'Manager can list materials' 'GET' '/api/materials?pageSize=100' $M $null @(200)

# ------------------------------------------------------------ 10c. suppliers, purchase requests and quotations

function Near($a, $b) { return [Math]::Abs([double]$a - [double]$b) -lt 0.005 }

Section '10c. Suppliers, purchase requests and quotations'

# ---- suppliers ----
$sa = Step 'Admin creates supplier A' 'POST' '/api/suppliers' $A @{ name = "Check Supplier A $run"; contactPerson = 'S. Rao'; phone = '9876500020'; email = 'a@check-supplier.com'; gstNumber = '29ABCDE1234F1Z5'; panNumber = 'ABCDE1234F'; address = '1, Mount Road, Chennai'; paymentTermsDays = 30 } @(201)
$supAId = [long]$sa.Json.id
Check 'The same supplier name again is refused' 'POST' '/api/suppliers' $A @{ name = "Check Supplier A $run"; paymentTermsDays = 30 } @(409)
Check 'A bad GST, PAN and payment terms are refused' 'POST' '/api/suppliers' $A @{ name = "Bad Supplier $run"; gstNumber = '123'; panNumber = 'xyz'; paymentTermsDays = 999 } @(400)
$sb = Step 'Admin creates supplier B' 'POST' '/api/suppliers' $A @{ name = "Check Supplier B $run"; paymentTermsDays = 15 } @(201)
$supBId = [long]$sb.Json.id
$sc = Step 'Admin creates supplier C' 'POST' '/api/suppliers' $A @{ name = "Check Supplier C $run"; paymentTermsDays = 0 } @(201)
$supCId = [long]$sc.Json.id
$sd = Step 'Admin creates supplier D' 'POST' '/api/suppliers' $A @{ name = "Check Supplier D $run"; paymentTermsDays = 45 } @(201)
$supDId = [long]$sd.Json.id
$sx = Step 'Admin creates supplier X (to be switched off)' 'POST' '/api/suppliers' $A @{ name = "Check Supplier X $run"; paymentTermsDays = 30 } @(201)
$supXId = [long]$sx.Json.id
Check 'Admin opens supplier A' 'GET' "/api/suppliers/$supAId" $A $null @(200)
Check 'Admin updates supplier A' 'PUT' "/api/suppliers/$supAId" $A @{ name = "Check Supplier A $run"; contactPerson = 'S. Rao'; phone = '9876500021'; email = 'a@check-supplier.com'; gstNumber = '29ABCDE1234F1Z5'; panNumber = 'ABCDE1234F'; address = '1, Mount Road, Chennai'; paymentTermsDays = 30 } @(200)
Check 'Manager can list suppliers' 'GET' '/api/suppliers' $M $null @(200)
Check 'Manager cannot create a supplier' 'POST' '/api/suppliers' $M @{ name = "Not allowed $run"; paymentTermsDays = 0 } @(403)
Check 'Admin switches supplier X off' 'POST' "/api/suppliers/$supXId/deactivate" $A $null @(204)

# ---- purchase request: write, edit, refuse bad input ----
$pr1 = Step 'Manager 1 writes a purchase request for his project' 'POST' '/api/purchase-requests' $M @{ projectId = $projA; requiredByDate = $nextWeek; priority = 'Normal'; notes = 'For the slab pour'; lines = @(@{ materialId = $matId; quantity = 200; note = '53 grade' }, @{ materialId = $steelId; quantity = 1500.5; note = $null }) } @(201)
$pr1Id = [long]$pr1.Json.id
Assert 'The request starts as a draft with a generated number' (($pr1.Json.status -eq 'Draft') -and ([string]$pr1.Json.prNumber -like 'PR-*'))
Assert 'The request has 2 lines' (@(AsList $pr1.Json.lines).Count -eq 2)
Check 'A request with no lines is refused' 'POST' '/api/purchase-requests' $M @{ projectId = $projA; requiredByDate = $nextWeek; priority = 'Normal'; lines = @() } @(400)
Check 'The same material twice is refused' 'POST' '/api/purchase-requests' $M @{ projectId = $projA; requiredByDate = $nextWeek; priority = 'Normal'; lines = @(@{ materialId = $matId; quantity = 1 }, @{ materialId = $matId; quantity = 2 }) } @(400)
Check 'A quantity of zero is refused' 'POST' '/api/purchase-requests' $M @{ projectId = $projA; requiredByDate = $nextWeek; priority = 'Normal'; lines = @(@{ materialId = $matId; quantity = 0 }) } @(400)
Check 'Half a bag is refused (bags have no decimals)' 'POST' '/api/purchase-requests' $M @{ projectId = $projA; requiredByDate = $nextWeek; priority = 'Normal'; lines = @(@{ materialId = $matId; quantity = 2.5 }) } @(422)
Check 'A required-by date in the past is refused' 'POST' '/api/purchase-requests' $M @{ projectId = $projA; requiredByDate = $yesterday; priority = 'Normal'; lines = @(@{ materialId = $matId; quantity = 1 }) } @(400)
Check 'Manager 1 cannot write a request for manager 2''s project: not found' 'POST' '/api/purchase-requests' $M @{ projectId = $projB; requiredByDate = $nextWeek; priority = 'Normal'; lines = @(@{ materialId = $matId; quantity = 1 }) } @(404)
Check 'Manager 1 opens his request' 'GET' "/api/purchase-requests/$pr1Id" $M $null @(200)
Check 'Manager 2 cannot open it: not found' 'GET' "/api/purchase-requests/$pr1Id" $M2 $null @(404)
$m1l = Step 'Manager 1 lists purchase requests' 'GET' '/api/purchase-requests?pageSize=100' $M $null @(200)
Assert 'Manager 1 sees his request' (@(AsList $m1l.Json.items | ForEach-Object { [long]$_.id }) -contains $pr1Id)
$m2l = Step 'Manager 2 lists purchase requests' 'GET' '/api/purchase-requests?pageSize=100' $M2 $null @(200)
Assert 'Manager 2 does NOT see it' (@(AsList $m2l.Json.items | ForEach-Object { [long]$_.id }) -notcontains $pr1Id)

$pg = Step 'Manager 1 opens the draft' 'GET' "/api/purchase-requests/$pr1Id" $M $null @(200)
$prEdit = @{ requiredByDate = $nextWeek; priority = 'Urgent'; notes = 'Updated'; lines = @(@{ materialId = $matId; quantity = 250; note = '53 grade' }, @{ materialId = $steelId; quantity = 1500.5; note = $null }); rowVersion = $pg.Json.rowVersion }
Check 'Manager edits the draft (cement 200 becomes 250)' 'PUT' "/api/purchase-requests/$pr1Id" $M $prEdit @(200)
Check 'Editing with the old version is refused (two people editing)' 'PUT' "/api/purchase-requests/$pr1Id" $M $prEdit @(409)
$pg = Step 'Manager 1 reads the updated request' 'GET' "/api/purchase-requests/$pr1Id" $M $null @(200)
$cementLine = [long]((@(AsList $pg.Json.lines) | Where-Object { [long]$_.materialId -eq $matId })[0].id)
$steelLine = [long]((@(AsList $pg.Json.lines) | Where-Object { [long]$_.materialId -eq $steelId })[0].id)
Assert 'The cement line now says 250 and the line ids did not change' ((@(AsList $pg.Json.lines) | Where-Object { [long]$_.id -eq $cementLine }).quantity -eq 250)

# ---- the approval cycle ----
Check 'Quotations cannot be recorded on a draft request' 'POST' "/api/purchase-requests/$pr1Id/quotations" $A @{ supplierId = $supAId; quotationDate = $today; lines = @(@{ purchaseRequestLineId = $cementLine; unitPrice = 400; taxPercent = 18 }) } @(422)
Check 'Manager cannot approve a draft (not allowed to approve at all)' 'POST' "/api/purchase-requests/$pr1Id/approve" $M @{ note = 'no' } @(403)
$sub = Step 'Manager 1 submits the request' 'POST' "/api/purchase-requests/$pr1Id/submit" $M $null @(200)
Assert 'The request is now submitted' ($sub.Json.status -eq 'Submitted')
Check 'A submitted request cannot be edited' 'PUT' "/api/purchase-requests/$pr1Id" $M $prEdit @(422)
Check 'Manager cannot approve a request' 'POST' "/api/purchase-requests/$pr1Id/approve" $M @{ note = 'not allowed' } @(403)
Check 'Rejecting without a reason is refused' 'POST' "/api/purchase-requests/$pr1Id/reject" $A @{ note = '' } @(400)
$ap = Step 'Admin approves the request' 'POST' "/api/purchase-requests/$pr1Id/approve" $A @{ note = 'Go ahead' } @(200)
Assert 'The request is now approved' ($ap.Json.status -eq 'Approved')
Check 'Approving it again is refused' 'POST' "/api/purchase-requests/$pr1Id/approve" $A @{ note = 'again' } @(422)
Check 'Manager (author) cannot cancel an approved request' 'POST' "/api/purchase-requests/$pr1Id/cancel" $M @{ reason = 'I changed my mind' } @(403)

# ---- reject, reopen, discard ----
$pr2 = Step 'Manager 1 writes a second request' 'POST' '/api/purchase-requests' $M @{ projectId = $projA; requiredByDate = $nextWeek; priority = 'Normal'; lines = @(@{ materialId = $matId; quantity = 10 }) } @(201)
$pr2Id = [long]$pr2.Json.id
Check 'Manager 1 submits it' 'POST' "/api/purchase-requests/$pr2Id/submit" $M $null @(200)
$rj = Step 'Admin rejects it with a reason' 'POST' "/api/purchase-requests/$pr2Id/reject" $A @{ note = 'Not needed this month' } @(200)
Assert 'The request is now rejected' ($rj.Json.status -eq 'Rejected')
$ro = Step 'Manager 1 reopens the rejected request' 'POST' "/api/purchase-requests/$pr2Id/reopen" $M $null @(200)
Assert 'The request is a draft again' ($ro.Json.status -eq 'Draft')
Check 'Manager 1 discards the draft' 'DELETE' "/api/purchase-requests/$pr2Id" $M $null @(204)
Check 'The discarded draft is gone' 'GET' "/api/purchase-requests/$pr2Id" $M $null @(404)
Check 'An approved request cannot be discarded' 'DELETE' "/api/purchase-requests/$pr1Id" $M $null @(422)

# ---- cancel ----
$pr3 = Step 'Manager 1 writes a third request' 'POST' '/api/purchase-requests' $M @{ projectId = $projA; requiredByDate = $nextWeek; priority = 'Normal'; lines = @(@{ materialId = $matId; quantity = 5 }) } @(201)
$pr3Id = [long]$pr3.Json.id
Check 'Manager 1 submits it' 'POST' "/api/purchase-requests/$pr3Id/submit" $M $null @(200)
Check 'Cancelling without a reason is refused' 'POST' "/api/purchase-requests/$pr3Id/cancel" $M @{ reason = '' } @(400)
$cn = Step 'The author cancels his submitted request' 'POST' "/api/purchase-requests/$pr3Id/cancel" $M @{ reason = 'Raised by mistake' } @(200)
Assert 'The request is now cancelled' ($cn.Json.status -eq 'Cancelled')
Check 'A cancelled request cannot be submitted' 'POST' "/api/purchase-requests/$pr3Id/submit" $M $null @(422)
$pr5 = Step 'Manager 1 writes a request the admin will cancel' 'POST' '/api/purchase-requests' $M @{ projectId = $projA; requiredByDate = $nextWeek; priority = 'Normal'; lines = @(@{ materialId = $matId; quantity = 7 }) } @(201)
$pr5Id = [long]$pr5.Json.id
Check 'Manager 1 submits it' 'POST' "/api/purchase-requests/$pr5Id/submit" $M $null @(200)
Check 'Admin approves it' 'POST' "/api/purchase-requests/$pr5Id/approve" $A @{ note = '' } @(200)
Check 'Admin cancels an approved request' 'POST' "/api/purchase-requests/$pr5Id/cancel" $A @{ reason = 'The supplier closed down' } @(200)

# ---- quotations ----
$pr4 = Step 'Manager 1 writes a request that stays a draft' 'POST' '/api/purchase-requests' $M @{ projectId = $projA; requiredByDate = $nextWeek; priority = 'Normal'; lines = @(@{ materialId = $matId; quantity = 3 }) } @(201)
$pr4Line = [long](@(AsList $pr4.Json.lines))[0].id
Check 'Manager cannot list quotations' 'GET' "/api/purchase-requests/$pr1Id/quotations" $M $null @(403)
Check 'Manager cannot see the comparison' 'GET' "/api/purchase-requests/$pr1Id/comparison" $M $null @(403)
Check 'Manager cannot record a quotation' 'POST' "/api/purchase-requests/$pr1Id/quotations" $M @{ supplierId = $supAId; quotationDate = $today; lines = @(@{ purchaseRequestLineId = $cementLine; unitPrice = 400; taxPercent = 18 }) } @(403)

$qa = Step 'Admin records the quotation of supplier A' 'POST' "/api/purchase-requests/$pr1Id/quotations" $A @{ supplierId = $supAId; quotationDate = $yesterday; validUntil = $nextMonth; deliveryDays = 7; paymentTermsDays = 30; notes = 'Ex-works'; lines = @(@{ purchaseRequestLineId = $cementLine; unitPrice = 420; taxPercent = 18 }, @{ purchaseRequestLineId = $steelLine; unitPrice = 64; taxPercent = 18 }) } @(201)
$qaId = [long]$qa.Json.id
Assert 'A quotation number is generated and supplier A totals 2,37,217.76' (([string]$qa.Json.quotationNumber -like 'QT-*') -and (Near $qa.Json.grandTotal 237217.76))
$qb = Step 'Admin records the quotation of supplier B' 'POST' "/api/purchase-requests/$pr1Id/quotations" $A @{ supplierId = $supBId; quotationDate = $yesterday; validUntil = $nextMonth; deliveryDays = 5; lines = @(@{ purchaseRequestLineId = $cementLine; unitPrice = 400; taxPercent = 18 }, @{ purchaseRequestLineId = $steelLine; unitPrice = 66; taxPercent = 18 }) } @(201)
$qbId = [long]$qb.Json.id
Assert 'Supplier B totals 2,34,858.94' (Near $qb.Json.grandTotal 234858.94)
$qc = Step 'Admin records a partial quotation of supplier C (cement only, very cheap)' 'POST' "/api/purchase-requests/$pr1Id/quotations" $A @{ supplierId = $supCId; quotationDate = $yesterday; validUntil = $nextMonth; lines = @(@{ purchaseRequestLineId = $cementLine; unitPrice = 380; taxPercent = 12 }) } @(201)
$qcId = [long]$qc.Json.id
Assert 'Supplier C covers 1 of 2 lines and totals 1,06,400.00' (($qc.Json.coversAllLines -eq $false) -and (Near $qc.Json.grandTotal 106400.00))
$qd = Step 'Admin records an EXPIRED quotation of supplier D (cheapest, but out of date)' 'POST' "/api/purchase-requests/$pr1Id/quotations" $A @{ supplierId = $supDId; quotationDate = $lastWeek; validUntil = $yesterday; lines = @(@{ purchaseRequestLineId = $cementLine; unitPrice = 300; taxPercent = 18 }, @{ purchaseRequestLineId = $steelLine; unitPrice = 50; taxPercent = 18 }) } @(201)
$qdId = [long]$qd.Json.id
Assert 'The quotation of supplier D is marked as expired' ($qd.Json.isExpired -eq $true)

Check 'The same supplier twice for one request is refused' 'POST' "/api/purchase-requests/$pr1Id/quotations" $A @{ supplierId = $supAId; quotationDate = $today; lines = @(@{ purchaseRequestLineId = $cementLine; unitPrice = 1; taxPercent = 0 }) } @(409)
Check 'A switched-off supplier cannot be used' 'POST' "/api/purchase-requests/$pr1Id/quotations" $A @{ supplierId = $supXId; quotationDate = $today; lines = @(@{ purchaseRequestLineId = $cementLine; unitPrice = 1; taxPercent = 0 }) } @(422)
Check 'A line of another request is refused' 'POST' "/api/purchase-requests/$pr1Id/quotations" $A @{ supplierId = $supXId; quotationDate = $today; lines = @(@{ purchaseRequestLineId = $pr4Line; unitPrice = 1; taxPercent = 0 }) } @(422)
Check 'A negative price is refused' 'POST' "/api/purchase-requests/$pr1Id/quotations" $A @{ supplierId = $supXId; quotationDate = $today; lines = @(@{ purchaseRequestLineId = $cementLine; unitPrice = -5; taxPercent = 0 }) } @(400)
Check 'GST of 150 percent is refused' 'POST' "/api/purchase-requests/$pr1Id/quotations" $A @{ supplierId = $supXId; quotationDate = $today; lines = @(@{ purchaseRequestLineId = $cementLine; unitPrice = 5; taxPercent = 150 }) } @(400)
Check 'A quotation with no lines is refused' 'POST' "/api/purchase-requests/$pr1Id/quotations" $A @{ supplierId = $supXId; quotationDate = $today; lines = @() } @(400)
Check 'Valid-until before the quotation date is refused' 'POST' "/api/purchase-requests/$pr1Id/quotations" $A @{ supplierId = $supXId; quotationDate = $today; validUntil = $yesterday; lines = @(@{ purchaseRequestLineId = $cementLine; unitPrice = 5; taxPercent = 0 }) } @(400)
Check 'A quotation cannot be recorded on a request that is only a draft' 'POST' "/api/purchase-requests/$($pr4.Json.id)/quotations" $A @{ supplierId = $supBId; quotationDate = $today; lines = @(@{ purchaseRequestLineId = $pr4Line; unitPrice = 400; taxPercent = 18 }) } @(422)

$ql = Step 'Admin lists the quotations of the request' 'GET' "/api/purchase-requests/$pr1Id/quotations" $A $null @(200)
Assert 'There are 4 quotations' (@(AsList $ql.Json).Count -eq 4)
$cmp = Step 'Admin opens the comparison' 'GET' "/api/purchase-requests/$pr1Id/comparison" $A $null @(200)
Assert 'The comparison has 2 lines and 4 suppliers' ((@(AsList $cmp.Json.lines).Count -eq 2) -and (@(AsList $cmp.Json.suppliers).Count -eq 4))
Assert 'The cheapest quotation is B: it covers every line and has not expired (C is partial, D is expired)' ([long]$cmp.Json.cheapestQuotationId -eq $qbId)

# ---- choose the winner ----
Check 'An expired quotation cannot be selected' 'POST' "/api/quotations/$qdId/select" $A $null @(422)
$s1 = Step 'Admin selects the quotation of supplier B' 'POST' "/api/quotations/$qbId/select" $A $null @(200)
Assert 'Supplier B is now selected' ($s1.Json.status -eq 'Selected')
$s2 = Step 'Admin changes the choice to supplier A' 'POST' "/api/quotations/$qaId/select" $A $null @(200)
$bNow = Step 'Admin reads quotation B again' 'GET' "/api/quotations/$qbId" $A $null @(200)
Assert 'Only one quotation is selected: A is selected and B went back to received' (($s2.Json.status -eq 'Selected') -and ($bNow.Json.status -eq 'Received'))
$aNow = Step 'Admin opens quotation A' 'GET' "/api/quotations/$qaId" $A $null @(200)
$qaBody = @{ quotationDate = $yesterday; validUntil = $nextMonth; deliveryDays = 7; paymentTermsDays = 30; lines = @(@{ purchaseRequestLineId = $cementLine; unitPrice = 415; taxPercent = 18 }, @{ purchaseRequestLineId = $steelLine; unitPrice = 64; taxPercent = 18 }); rowVersion = $aNow.Json.rowVersion }
Check 'A selected quotation cannot be edited' 'PUT' "/api/quotations/$qaId" $A $qaBody @(422)
Check 'A selected quotation cannot be deleted' 'DELETE' "/api/quotations/$qaId" $A $null @(422)
Check 'Admin unselects quotation A' 'POST' "/api/quotations/$qaId/unselect" $A $null @(200)
$aNow = Step 'Admin opens quotation A again' 'GET' "/api/quotations/$qaId" $A $null @(200)
$qaBody.rowVersion = $aNow.Json.rowVersion
$upd = Step 'Admin edits quotation A (cement price 420 becomes 415)' 'PUT' "/api/quotations/$qaId" $A $qaBody @(200)
Assert 'Supplier A now totals 2,35,742.76 (cement 250 x 415 = 1,03,750 + 18 percent)' (Near $upd.Json.grandTotal 235742.76)
Check 'Editing with the old version is refused (two people editing)' 'PUT' "/api/quotations/$qaId" $A $qaBody @(409)
Check 'Admin deletes the partial quotation of supplier C' 'DELETE' "/api/quotations/$qcId" $A $null @(204)
Check 'The deleted quotation is gone' 'GET' "/api/quotations/$qcId" $A $null @(404)
Check 'Admin selects the best quotation (B) again' 'POST' "/api/quotations/$qbId/select" $A $null @(200)
Check 'Admin lists all purchase requests' 'GET' '/api/purchase-requests?pageSize=100' $A $null @(200)

# ------------------------------------------------------------ 10d. purchase orders and goods receipts

Section '10d. Purchase orders, goods receipts and the stock they create'

function PoLine($po, [long]$materialId) {
    return (@(AsList $po.lines) | Where-Object { [long]$_.materialId -eq $materialId } | Select-Object -First 1)
}

# ---- what is left to order ----
$rem0 = Step 'Admin reads what is left to order on the approved request' 'GET' "/api/purchase-requests/$pr1Id/remaining" $A $null @(200)
$remCement0 = (@(AsList $rem0.Json) | Where-Object { [long]$_.purchaseRequestLineId -eq $cementLine })[0]
$remSteel0 = (@(AsList $rem0.Json) | Where-Object { [long]$_.purchaseRequestLineId -eq $steelLine })[0]
Assert 'Nothing is ordered yet: cement 250 and steel 1500.5 are both left' (($remCement0.remainingQuantity -eq 250) -and ($remSteel0.remainingQuantity -eq 1500.5))
Check 'Manager cannot see what is left to order' 'GET' "/api/purchase-requests/$pr1Id/remaining" $M $null @(403)

# ---- refusals before the first order ----
$poOne = @{ supplierId = $supAId; expectedDeliveryDate = $nextWeek; paymentTermsDays = 30; lines = @(@{ purchaseRequestLineId = $cementLine; quantity = 10; unitPrice = 415; taxPercent = 18 }) }
Check 'Manager cannot create a purchase order' 'POST' "/api/purchase-requests/$pr1Id/purchase-orders" $M $poOne @(403)
Check 'An order on a request that is only a draft is refused' 'POST' "/api/purchase-requests/$($pr4.Json.id)/purchase-orders" $A @{ supplierId = $supAId; paymentTermsDays = 30; lines = @(@{ purchaseRequestLineId = $pr4Line; quantity = 1; unitPrice = 1; taxPercent = 0 }) } @(422)
Check 'An order with no lines is refused' 'POST' "/api/purchase-requests/$pr1Id/purchase-orders" $A @{ supplierId = $supAId; paymentTermsDays = 30; lines = @() } @(400)
Check 'A price is required when there is no quotation' 'POST' "/api/purchase-requests/$pr1Id/purchase-orders" $A @{ supplierId = $supAId; paymentTermsDays = 30; lines = @(@{ purchaseRequestLineId = $cementLine; quantity = 10 }) } @(400)
Check 'A negative price is refused' 'POST' "/api/purchase-requests/$pr1Id/purchase-orders" $A @{ supplierId = $supAId; paymentTermsDays = 30; lines = @(@{ purchaseRequestLineId = $cementLine; quantity = 10; unitPrice = -1; taxPercent = 18 }) } @(400)
Check 'Half a bag is refused (bags have no decimals)' 'POST' "/api/purchase-requests/$pr1Id/purchase-orders" $A @{ supplierId = $supAId; paymentTermsDays = 30; lines = @(@{ purchaseRequestLineId = $cementLine; quantity = 2.5; unitPrice = 415; taxPercent = 18 }) } @(422)
Check 'An order for more than was requested is refused (251 of 250)' 'POST' "/api/purchase-requests/$pr1Id/purchase-orders" $A @{ supplierId = $supAId; paymentTermsDays = 30; lines = @(@{ purchaseRequestLineId = $cementLine; quantity = 251; unitPrice = 415; taxPercent = 18 }) } @(422)
Check 'A switched-off supplier cannot be used' 'POST' "/api/purchase-requests/$pr1Id/purchase-orders" $A @{ supplierId = $supXId; paymentTermsDays = 30; lines = @(@{ purchaseRequestLineId = $cementLine; quantity = 10; unitPrice = 415; taxPercent = 18 }) } @(422)
Check 'A quotation of another supplier is refused' 'POST' "/api/purchase-requests/$pr1Id/purchase-orders" $A @{ supplierId = $supAId; quotationId = $qbId; paymentTermsDays = 30; lines = @(@{ purchaseRequestLineId = $cementLine; quantity = 10 }) } @(422)
Check 'An expired quotation cannot be used' 'POST' "/api/purchase-requests/$pr1Id/purchase-orders" $A @{ supplierId = $supDId; quotationId = $qdId; paymentTermsDays = 30; lines = @(@{ purchaseRequestLineId = $cementLine; quantity = 10 }) } @(422)
Check 'A line of another request is refused' 'POST' "/api/purchase-requests/$pr1Id/purchase-orders" $A @{ supplierId = $supAId; paymentTermsDays = 30; lines = @(@{ purchaseRequestLineId = $pr4Line; quantity = 1; unitPrice = 1; taxPercent = 0 }) } @(422)

# ---- the first order, from the quotation of supplier B ----
$po1r = Step 'Admin creates an order from the quotation of supplier B (prices come from the quotation)' 'POST' "/api/purchase-requests/$pr1Id/purchase-orders" $A @{ supplierId = $supBId; quotationId = $qbId; expectedDeliveryDate = $nextWeek; paymentTermsDays = 15; notes = 'Slab pour materials'; lines = @(@{ purchaseRequestLineId = $cementLine; quantity = 150 }, @{ purchaseRequestLineId = $steelLine; quantity = 1000 }) } @(201)
$po1Id = [long]$po1r.Json.id
Assert 'The order is a draft with a generated number, and the prices of the quotation (150 x 400 + 1000 x 66, with GST = 1,48,680.00)' (([string]$po1r.Json.status -eq 'Draft') -and ([string]$po1r.Json.poNumber -like 'PO-*') -and (Near $po1r.Json.grandTotal 148680.00) -and (Near (PoLine $po1r.Json $matId).unitPrice 400))
$prNow = Step 'Admin reads the request' 'GET' "/api/purchase-requests/$pr1Id" $A $null @(200)
Assert 'The request is now marked as Ordered' ($prNow.Json.status -eq 'Ordered')
Check 'A quotation cannot be edited once the request is ordered' 'PUT' "/api/quotations/$qaId" $A $qaBody @(422)

$mpl = Step 'Manager 1 lists purchase orders' 'GET' '/api/purchase-orders?pageSize=100' $M $null @(200)
Assert 'Manager 1 sees the order of his project' (@(AsList $mpl.Json.items | ForEach-Object { [long]$_.id }) -contains $po1Id)
$m2pl = Step 'Manager 2 lists purchase orders' 'GET' '/api/purchase-orders?pageSize=100' $M2 $null @(200)
Assert 'Manager 2 does NOT see it' (@(AsList $m2pl.Json.items | ForEach-Object { [long]$_.id }) -notcontains $po1Id)
$mpo = Step 'Manager 1 opens the order' 'GET' "/api/purchase-orders/$po1Id" $M $null @(200)
Assert 'The manager sees quantities but not prices' (($mpo.Json.pricesHidden -eq $true) -and ($mpo.Json.grandTotal -eq 0) -and ((PoLine $mpo.Json $matId).orderedQuantity -eq 150) -and ((PoLine $mpo.Json $matId).unitPrice -eq 0))
Check 'Manager 2 cannot open it: not found' 'GET' "/api/purchase-orders/$po1Id" $M2 $null @(404)

# ---- edit the draft ----
$pog = Step 'Admin opens the draft order' 'GET' "/api/purchase-orders/$po1Id" $A $null @(200)
$poEdit = @{ expectedDeliveryDate = $nextWeek; paymentTermsDays = 15; notes = 'Slab pour, floor 3'; lines = @(@{ purchaseRequestLineId = $cementLine; quantity = 160; unitPrice = 400; taxPercent = 18 }, @{ purchaseRequestLineId = $steelLine; quantity = 1000; unitPrice = 66; taxPercent = 18 }); rowVersion = $pog.Json.rowVersion }
Check 'Manager cannot edit an order' 'PUT' "/api/purchase-orders/$po1Id" $M $poEdit @(403)
$poUpd = Step 'Admin edits the draft (cement 150 becomes 160)' 'PUT' "/api/purchase-orders/$po1Id" $A $poEdit @(200)
Assert 'The order now totals 1,53,400.00 and the line ids did not change' ((Near $poUpd.Json.grandTotal 153400.00) -and ((PoLine $pog.Json $matId).id -eq (PoLine $poUpd.Json $matId).id))
Check 'Editing with the old version is refused (two people editing)' 'PUT' "/api/purchase-orders/$po1Id" $A $poEdit @(409)
$pog = Step 'Admin reads the order again' 'GET' "/api/purchase-orders/$po1Id" $A $null @(200)
$cLine = [long](PoLine $pog.Json $matId).id
$sLine = [long](PoLine $pog.Json $steelId).id

# ---- a draft cannot receive goods; approve ----
$grBody = @{ locationId = $siteAId; receiptDate = $today; deliveryNoteNumber = "DN-$run"; lines = @(@{ purchaseOrderLineId = $cLine; acceptedQuantity = 10; rejectedQuantity = 0 }) }
Check 'Goods cannot be received on a draft order' 'POST' "/api/purchase-orders/$po1Id/goods-receipts" $M $grBody @(422)
Check 'Manager cannot approve an order' 'POST' "/api/purchase-orders/$po1Id/approve" $M $null @(403)
$apv = Step 'Admin approves the order' 'POST' "/api/purchase-orders/$po1Id/approve" $A $null @(200)
Assert 'The order is now approved' ($apv.Json.status -eq 'Approved')
Check 'Approving it again is refused' 'POST' "/api/purchase-orders/$po1Id/approve" $A $null @(422)
Check 'An approved order cannot be edited' 'PUT' "/api/purchase-orders/$po1Id" $A $poEdit @(422)
Check 'An approved order cannot be discarded' 'DELETE' "/api/purchase-orders/$po1Id" $A $null @(422)

# ---- a second order, then cancel and discard (the quantity is freed each time) ----
$po2r = Step 'Admin creates a second order (supplier A) for the rest of the request' 'POST' "/api/purchase-requests/$pr1Id/purchase-orders" $A @{ supplierId = $supAId; paymentTermsDays = 30; lines = @(@{ purchaseRequestLineId = $cementLine; quantity = 90; unitPrice = 415; taxPercent = 18 }, @{ purchaseRequestLineId = $steelLine; quantity = 500.5; unitPrice = 64; taxPercent = 18 }) } @(201)
$po2Id = [long]$po2r.Json.id
Assert 'The second order totals 81,870.76' (Near $po2r.Json.grandTotal 81870.76)
$rem1 = Step 'Admin reads what is left' 'GET' "/api/purchase-requests/$pr1Id/remaining" $A $null @(200)
Assert 'Everything is now on an order: nothing is left' (@(@(AsList $rem1.Json) | Where-Object { $_.remainingQuantity -ne 0 }).Count -eq 0)
Check 'One more bag is refused' 'POST' "/api/purchase-requests/$pr1Id/purchase-orders" $A @{ supplierId = $supAId; paymentTermsDays = 30; lines = @(@{ purchaseRequestLineId = $cementLine; quantity = 1; unitPrice = 415; taxPercent = 18 }) } @(422)
Check 'Cancelling without a reason is refused' 'POST' "/api/purchase-orders/$po2Id/cancel" $A @{ reason = '' } @(400)
$po2c = Step 'Admin cancels the second order' 'POST' "/api/purchase-orders/$po2Id/cancel" $A @{ reason = 'The supplier could not deliver in time' } @(200)
Assert 'The second order is cancelled' ($po2c.Json.status -eq 'Cancelled')
$rem2 = Step 'Admin reads what is left' 'GET' "/api/purchase-requests/$pr1Id/remaining" $A $null @(200)
$remCement2 = (@(AsList $rem2.Json) | Where-Object { [long]$_.purchaseRequestLineId -eq $cementLine })[0]
$remSteel2 = (@(AsList $rem2.Json) | Where-Object { [long]$_.purchaseRequestLineId -eq $steelLine })[0]
Assert 'The cancelled order freed its quantity: cement 90 and steel 500.5 are left again' (($remCement2.remainingQuantity -eq 90) -and ($remSteel2.remainingQuantity -eq 500.5))
Check 'A cancelled order cannot be approved' 'POST' "/api/purchase-orders/$po2Id/approve" $A $null @(422)
$po3r = Step 'Admin creates a draft order to discard' 'POST' "/api/purchase-requests/$pr1Id/purchase-orders" $A @{ supplierId = $supAId; paymentTermsDays = 30; lines = @(@{ purchaseRequestLineId = $cementLine; quantity = 5; unitPrice = 415; taxPercent = 18 }) } @(201)
$po3Id = [long]$po3r.Json.id
Check 'Admin discards the draft order' 'DELETE' "/api/purchase-orders/$po3Id" $A $null @(204)
Check 'The discarded order is gone' 'GET' "/api/purchase-orders/$po3Id" $A $null @(404)
$prStill = Step 'Admin reads the request' 'GET' "/api/purchase-requests/$pr1Id" $A $null @(200)
Assert 'The request stays Ordered while one live order remains' ($prStill.Json.status -eq 'Ordered')

# ---- refusals when receiving goods ----
Check 'Manager 2 cannot receive goods on manager 1''s order: not found' 'POST' "/api/purchase-orders/$po1Id/goods-receipts" $M2 $grBody @(404)
Check 'Manager cannot receive straight into the warehouse' 'POST' "/api/purchase-orders/$po1Id/goods-receipts" $M @{ locationId = $whId; receiptDate = $today; lines = @(@{ purchaseOrderLineId = $cLine; acceptedQuantity = 10; rejectedQuantity = 0 }) } @(403)
Check 'Manager cannot receive into another manager''s store: not found' 'POST' "/api/purchase-orders/$po1Id/goods-receipts" $M @{ locationId = $siteBId; receiptDate = $today; lines = @(@{ purchaseOrderLineId = $cLine; acceptedQuantity = 10; rejectedQuantity = 0 }) } @(404)
Check 'Even an admin cannot receive into a store of another project' 'POST' "/api/purchase-orders/$po1Id/goods-receipts" $A @{ locationId = $siteBId; receiptDate = $today; lines = @(@{ purchaseOrderLineId = $cLine; acceptedQuantity = 10; rejectedQuantity = 0 }) } @(422)
Check 'More than ordered is refused (161 of 160 bags)' 'POST' "/api/purchase-orders/$po1Id/goods-receipts" $M @{ locationId = $siteAId; receiptDate = $today; lines = @(@{ purchaseOrderLineId = $cLine; acceptedQuantity = 161; rejectedQuantity = 0 }) } @(422)
Check 'Half a bag is refused' 'POST' "/api/purchase-orders/$po1Id/goods-receipts" $M @{ locationId = $siteAId; receiptDate = $today; lines = @(@{ purchaseOrderLineId = $cLine; acceptedQuantity = 5.5; rejectedQuantity = 0 }) } @(422)
Check 'A line with nothing received is refused' 'POST' "/api/purchase-orders/$po1Id/goods-receipts" $M @{ locationId = $siteAId; receiptDate = $today; lines = @(@{ purchaseOrderLineId = $cLine; acceptedQuantity = 0; rejectedQuantity = 0 }) } @(400)
Check 'Rejected goods need a reason' 'POST' "/api/purchase-orders/$po1Id/goods-receipts" $M @{ locationId = $siteAId; receiptDate = $today; lines = @(@{ purchaseOrderLineId = $cLine; acceptedQuantity = 10; rejectedQuantity = 5 }) } @(400)
Check 'A receipt with no lines is refused' 'POST' "/api/purchase-orders/$po1Id/goods-receipts" $M @{ locationId = $siteAId; receiptDate = $today; lines = @() } @(400)
Check 'A receipt dated in the future is refused' 'POST' "/api/purchase-orders/$po1Id/goods-receipts" $M @{ locationId = $siteAId; receiptDate = $tomorrow; lines = @(@{ purchaseOrderLineId = $cLine; acceptedQuantity = 10; rejectedQuantity = 0 }) } @(400)
Check 'A receipt dated before the order is refused' 'POST' "/api/purchase-orders/$po1Id/goods-receipts" $M @{ locationId = $siteAId; receiptDate = $yesterday; lines = @(@{ purchaseOrderLineId = $cLine; acceptedQuantity = 10; rejectedQuantity = 0 }) } @(422)
Check 'A line of another order is refused' 'POST' "/api/purchase-orders/$po1Id/goods-receipts" $M @{ locationId = $siteAId; receiptDate = $today; lines = @(@{ purchaseOrderLineId = 999999999; acceptedQuantity = 10; rejectedQuantity = 0 }) } @(422)

# ---- the first delivery: partly accepted, partly rejected ----
$cementBefore = Qty $A $matId $siteAId
$steelBefore = Qty $A $steelId $siteAId
$grKey = [guid]::NewGuid().ToString()
$grFirst = @{ locationId = $siteAId; receiptDate = $today; deliveryNoteNumber = "DN-$run-1"; notes = 'First truck'; idempotencyKey = $grKey; lines = @(@{ purchaseOrderLineId = $cLine; acceptedQuantity = 100; rejectedQuantity = 10; rejectionReason = 'Torn bags' }, @{ purchaseOrderLineId = $sLine; acceptedQuantity = 500; rejectedQuantity = 0 }) }
$gr1 = Step 'Manager receives the first delivery' 'POST' "/api/purchase-orders/$po1Id/goods-receipts" $M $grFirst @(201)
$gr1Id = [long]$gr1.Json.id
Assert 'The receipt is posted with a generated number' (([string]$gr1.Json.status -eq 'Posted') -and ([string]$gr1.Json.grnNumber -like 'GR-*'))
Assert 'The accepted goods are now in stock: cement + 100 and steel + 500 (the 10 rejected bags are not)' (((Qty $A $matId $siteAId) -eq ($cementBefore + 100)) -and ((Qty $A $steelId $siteAId) -eq ($steelBefore + 500)))
$po1n = Step 'Admin reads the order' 'GET' "/api/purchase-orders/$po1Id" $A $null @(200)
$pc = PoLine $po1n.Json $matId
Assert 'The order is partially received: cement 100 accepted, 10 rejected, 60 still expected' (($po1n.Json.status -eq 'PartiallyReceived') -and ($pc.acceptedQuantity -eq 100) -and ($pc.rejectedQuantity -eq 10) -and ($pc.remainingQuantity -eq 60))

$grd = Step 'Admin opens the receipt' 'GET' "/api/goods-receipts/$gr1Id" $A $null @(200)
$grCementLine = (@(AsList $grd.Json.lines) | Where-Object { [long]$_.materialId -eq $matId })[0]
$mvId = [long]$grCementLine.stockMovementId
$mv = Step 'Admin opens the stock movement the receipt created' 'GET' "/api/stock-movements/$mvId" $A $null @(200)
Assert 'It is a stock receipt of 100 bags that carries the receipt number' (($mv.Json.movementType -eq 'Receipt') -and ($mv.Json.quantity -eq 100) -and ([string]$mv.Json.reference -eq [string]$gr1.Json.grnNumber))
Assert 'The movement knows it came from a goods receipt, so it offers no Reverse button' (($mv.Json.referenceType -eq 'GoodsReceipt') -and ($mv.Json.canReverse -eq $false))
Check 'The stock of a goods receipt cannot be reversed on its own' 'POST' "/api/stock-movements/$mvId/reverse" $A @{ reason = 'Trying to reverse it directly' } @(422)

$gr1again = Step 'The same request key again returns the same receipt and posts nothing new' 'POST' "/api/purchase-orders/$po1Id/goods-receipts" $M $grFirst @(200)
Assert 'It is the same receipt and the stock did not change' (([long]$gr1again.Json.id -eq $gr1Id) -and ((Qty $A $matId $siteAId) -eq ($cementBefore + 100)))
Check 'More than what is still expected is refused (61 of 60 bags)' 'POST' "/api/purchase-orders/$po1Id/goods-receipts" $M @{ locationId = $siteAId; receiptDate = $today; lines = @(@{ purchaseOrderLineId = $cLine; acceptedQuantity = 61; rejectedQuantity = 0 }) } @(422)
Check 'Manager cannot cancel a receipt' 'POST' "/api/goods-receipts/$gr1Id/cancel" $M @{ reason = 'I would like to cancel it' } @(403)
Check 'Manager 1 opens the receipt of his project' 'GET' "/api/goods-receipts/$gr1Id" $M $null @(200)
Check 'Manager 2 cannot open it: not found' 'GET' "/api/goods-receipts/$gr1Id" $M2 $null @(404)
$mgl = Step 'Manager 1 lists goods receipts' 'GET' '/api/goods-receipts?pageSize=100' $M $null @(200)
Assert 'Manager 1 sees his receipt' (@(AsList $mgl.Json.items | ForEach-Object { [long]$_.id }) -contains $gr1Id)
$m2gl = Step 'Manager 2 lists goods receipts' 'GET' '/api/goods-receipts?pageSize=100' $M2 $null @(200)
Assert 'Manager 2 does NOT see it' (@(AsList $m2gl.Json.items | ForEach-Object { [long]$_.id }) -notcontains $gr1Id)

# ---- the rest of the delivery: the order becomes Received ----
$gr2 = Step 'Manager receives the rest (cement 60, steel 500)' 'POST' "/api/purchase-orders/$po1Id/goods-receipts" $M @{ locationId = $siteAId; receiptDate = $today; deliveryNoteNumber = "DN-$run-2"; lines = @(@{ purchaseOrderLineId = $cLine; acceptedQuantity = 60; rejectedQuantity = 0 }, @{ purchaseOrderLineId = $sLine; acceptedQuantity = 500; rejectedQuantity = 0 }) } @(201)
$gr2Id = [long]$gr2.Json.id
$po1n = Step 'Admin reads the order' 'GET' "/api/purchase-orders/$po1Id" $A $null @(200)
Assert 'The order is now fully Received' ($po1n.Json.status -eq 'Received')
Assert 'Stock: cement + 160 and steel + 1000' (((Qty $A $matId $siteAId) -eq ($cementBefore + 160)) -and ((Qty $A $steelId $siteAId) -eq ($steelBefore + 1000)))
Check 'Goods cannot be received on a fully received order' 'POST' "/api/purchase-orders/$po1Id/goods-receipts" $M @{ locationId = $siteAId; receiptDate = $today; lines = @(@{ purchaseOrderLineId = $cLine; acceptedQuantity = 1; rejectedQuantity = 0 }) } @(422)

# ---- cancel a wrong receipt: the stock goes back ----
Check 'Cancelling a receipt without a reason is refused' 'POST' "/api/goods-receipts/$gr2Id/cancel" $A @{ reason = '' } @(400)
$cx2 = Step 'Admin cancels the second receipt' 'POST' "/api/goods-receipts/$gr2Id/cancel" $A @{ reason = 'The wrong material was delivered' } @(200)
Assert 'The receipt is cancelled' ($cx2.Json.status -eq 'Cancelled')
Assert 'The stock went back: cement + 100 and steel + 500 again' (((Qty $A $matId $siteAId) -eq ($cementBefore + 100)) -and ((Qty $A $steelId $siteAId) -eq ($steelBefore + 500)))
$po1n = Step 'Admin reads the order' 'GET' "/api/purchase-orders/$po1Id" $A $null @(200)
Assert 'The order is partially received again' ($po1n.Json.status -eq 'PartiallyReceived')
Check 'Cancelling the same receipt twice is refused' 'POST' "/api/goods-receipts/$gr2Id/cancel" $A @{ reason = 'Trying a second time' } @(422)

# ---- stock that has been used cannot be taken back ----
$use = Step 'Admin issues 140 bags from the store to the project' 'POST' '/api/stock-movements' $A @{ movementType = 'Issue'; materialId = $matId; sourceLocationId = $siteAId; projectId = $projA; quantity = 140; transactionDate = $today; reference = 'Used on the slab' } @(201)
Check 'A receipt cannot be cancelled once its stock has been used (only 5 bags are left)' 'POST' "/api/goods-receipts/$gr1Id/cancel" $A @{ reason = 'Cancelling after the bags were used' } @(422)
$po1n = Step 'Admin reads the order' 'GET' "/api/purchase-orders/$po1Id" $A $null @(200)
Assert 'Nothing changed: the order is still partially received, with 100 bags accepted' (($po1n.Json.status -eq 'PartiallyReceived') -and ((PoLine $po1n.Json $matId).acceptedQuantity -eq 100))
Check 'Admin reverses the issue' 'POST' "/api/stock-movements/$([long]$use.Json.id)/reverse" $A @{ reason = 'Issued by mistake' } @(201)
$cx1 = Step 'Admin cancels the first receipt' 'POST' "/api/goods-receipts/$gr1Id/cancel" $A @{ reason = 'The whole delivery was refused at the gate' } @(200)
Assert 'Stock is back to where it started' (((Qty $A $matId $siteAId) -eq $cementBefore) -and ((Qty $A $steelId $siteAId) -eq $steelBefore))
$po1n = Step 'Admin reads the order' 'GET' "/api/purchase-orders/$po1Id" $A $null @(200)
Assert 'The order is back to Approved with nothing accepted' (($po1n.Json.status -eq 'Approved') -and ((PoLine $po1n.Json $matId).acceptedQuantity -eq 0) -and ((PoLine $po1n.Json $matId).rejectedQuantity -eq 0))

# ---- close short ----
Check 'An order with no deliveries cannot be closed short' 'POST' "/api/purchase-orders/$po1Id/close" $A @{ reason = 'Nothing came' } @(422)
$gr3 = Step 'Manager receives 50 bags' 'POST' "/api/purchase-orders/$po1Id/goods-receipts" $M @{ locationId = $siteAId; receiptDate = $today; deliveryNoteNumber = "DN-$run-3"; lines = @(@{ purchaseOrderLineId = $cLine; acceptedQuantity = 50; rejectedQuantity = 0 }) } @(201)
$gr3Id = [long]$gr3.Json.id
Check 'Closing without a reason is refused' 'POST' "/api/purchase-orders/$po1Id/close" $A @{ reason = '' } @(400)
Check 'Manager cannot close an order' 'POST' "/api/purchase-orders/$po1Id/close" $M @{ reason = 'No more deliveries are coming' } @(403)
$cls = Step 'Admin closes the order short' 'POST' "/api/purchase-orders/$po1Id/close" $A @{ reason = 'The supplier cannot deliver the rest' } @(200)
Assert 'The order is now Closed' ($cls.Json.status -eq 'Closed')
Check 'Goods cannot be received on a closed order' 'POST' "/api/purchase-orders/$po1Id/goods-receipts" $M @{ locationId = $siteAId; receiptDate = $today; lines = @(@{ purchaseOrderLineId = $cLine; acceptedQuantity = 1; rejectedQuantity = 0 }) } @(422)
Check 'A closed order cannot be cancelled' 'POST' "/api/purchase-orders/$po1Id/cancel" $A @{ reason = 'Cancelling a closed order' } @(422)
Check 'A receipt of a closed order cannot be cancelled' 'POST' "/api/goods-receipts/$gr3Id/cancel" $A @{ reason = 'Cancelling after the order closed' } @(422)
$rem3 = Step 'Admin reads what is left to order' 'GET' "/api/purchase-requests/$pr1Id/remaining" $A $null @(200)
$remCement3 = (@(AsList $rem3.Json) | Where-Object { [long]$_.purchaseRequestLineId -eq $cementLine })[0]
$remSteel3 = (@(AsList $rem3.Json) | Where-Object { [long]$_.purchaseRequestLineId -eq $steelLine })[0]
Assert 'Closing frees what never arrived: cement 200 left (250 - 50 received) and all 1500.5 kg of steel' (($remCement3.remainingQuantity -eq 200) -and ($remSteel3.remainingQuantity -eq 1500.5))

# ---- an order that has receipts cannot be cancelled ----
$po4r = Step 'Admin creates another order for the freed cement (20 bags)' 'POST' "/api/purchase-requests/$pr1Id/purchase-orders" $A @{ supplierId = $supAId; paymentTermsDays = 30; lines = @(@{ purchaseRequestLineId = $cementLine; quantity = 20; unitPrice = 415; taxPercent = 18 }) } @(201)
$po4Id = [long]$po4r.Json.id
$po4Line = [long](PoLine $po4r.Json $matId).id
Check 'Admin approves it' 'POST' "/api/purchase-orders/$po4Id/approve" $A $null @(200)
$gr4 = Step 'Manager receives 5 bags on it' 'POST' "/api/purchase-orders/$po4Id/goods-receipts" $M @{ locationId = $siteAId; receiptDate = $today; lines = @(@{ purchaseOrderLineId = $po4Line; acceptedQuantity = 5; rejectedQuantity = 0 }) } @(201)
Check 'An order that has receipts cannot be cancelled' 'POST' "/api/purchase-orders/$po4Id/cancel" $A @{ reason = 'Trying to cancel with receipts' } @(422)
Check 'Admin cancels the receipt' 'POST' "/api/goods-receipts/$([long]$gr4.Json.id)/cancel" $A @{ reason = 'Delivered to the wrong site' } @(200)
Check 'Now the order can be cancelled' 'POST' "/api/purchase-orders/$po4Id/cancel" $A @{ reason = 'No longer needed' } @(200)

# ---- lists ----
$pol = Step 'Admin lists the closed orders of the project' 'GET' "/api/purchase-orders?projectId=$projA&status=Closed&pageSize=100" $A $null @(200)
Assert 'The closed order is in the list' (@(AsList $pol.Json.items | ForEach-Object { [long]$_.id }) -contains $po1Id)
Check 'Admin lists all goods receipts' 'GET' '/api/goods-receipts?pageSize=100' $A $null @(200)
Check 'Admin lists the posted receipts of the order' 'GET' "/api/goods-receipts?purchaseOrderId=$po1Id&status=Posted" $A $null @(200)
Check 'Manager 1 cannot filter orders by manager 2''s project: not found' 'GET' "/api/purchase-orders?projectId=$projB" $M $null @(404)

# ------------------------------------------------------------ 10e. finance: categories, limits, budgets and expenses

Section '10e. Finance: categories, approval limits, budgets and expenses'

$old45 = IstDate (-45)

# ---- expense categories ----
# The API creates the standard categories when it starts. If that did not happen, create two here and say so.
$cl0 = Api 'GET' '/api/expense-categories' $A $null
if (@(AsList $cl0.Json).Count -lt 2) {
    Write-Host '  NOTE  The standard expense categories were missing. Creating two through the API. Check that FinanceSetupSeeder runs at start-up.' -ForegroundColor Yellow
    $null = Api 'POST' '/api/expense-categories' $A @{ name = 'Materials' }
    $null = Api 'POST' '/api/expense-categories' $A @{ name = 'Labour' }
}
$cl = Step 'Admin lists the expense categories' 'GET' '/api/expense-categories' $A $null @(200)
$catList = @(AsList $cl.Json)
Assert 'There are at least two categories to use' ($catList.Count -ge 2)
$catMat = [long]$catList[0].id
$catLab = [long]$catList[1].id

$nc = Step 'Admin creates a category' 'POST' '/api/expense-categories' $A @{ name = "Check Category $run" } @(201)
$newCatId = [long]$nc.Json.id
Check 'The same category again is refused' 'POST' '/api/expense-categories' $A @{ name = "Check Category $run" } @(409)
Check 'An empty category name is refused' 'POST' '/api/expense-categories' $A @{ name = '' } @(400)
Check 'Admin renames the category' 'PUT' "/api/expense-categories/$newCatId" $A @{ name = "Check Category $run" } @(200)
Check 'Manager can list the categories' 'GET' '/api/expense-categories' $M $null @(200)
Check 'Manager cannot create a category' 'POST' '/api/expense-categories' $M @{ name = "Not allowed $run" } @(403)

# ---- approval limits (clean start: remove limits left by an earlier run) ----
$null = Api 'DELETE' "/api/approval-limits/$m1Id" $A $null
$null = Api 'DELETE' "/api/approval-limits/$m2Id" $A $null
Check 'Admin lists the approval limits' 'GET' '/api/approval-limits' $A $null @(200)
Check 'Manager cannot list the approval limits' 'GET' '/api/approval-limits' $M $null @(403)
$me0 = Step 'Manager 1 reads his own approval right' 'GET' '/api/approval-limits/me' $M $null @(200)
Assert 'Manager 1 has no limit yet and is not an admin' (($null -eq $me0.Json.limit) -and ($me0.Json.isAdmin -eq $false))
$meA = Step 'Admin reads his own approval right' 'GET' '/api/approval-limits/me' $A $null @(200)
Assert 'The admin can approve any amount' ($meA.Json.isAdmin -eq $true)
Check 'A limit of zero is refused' 'PUT' "/api/approval-limits/$m2Id" $A @{ limit = 0 } @(400)
Check 'A negative limit is refused' 'PUT' "/api/approval-limits/$m2Id" $A @{ limit = -5 } @(400)
Check 'A limit with 3 decimals is refused' 'PUT' "/api/approval-limits/$m2Id" $A @{ limit = 100.123 } @(400)
Check 'Manager cannot set a limit' 'PUT' "/api/approval-limits/$m2Id" $M @{ limit = 100 } @(403)
Check 'A limit for an unknown user is refused: not found' 'PUT' '/api/approval-limits/999999999' $A @{ limit = 100 } @(404)
Check 'Admin sets a limit of 5,000 for manager 2' 'PUT' "/api/approval-limits/$m2Id" $A @{ limit = 5000 } @(200)
$ll = Step 'Admin lists the limits' 'GET' '/api/approval-limits' $A $null @(200)
Assert 'The list holds the limit of manager 2' (@(@(AsList $ll.Json) | Where-Object { [long]$_.userId -eq $m2Id }).Count -eq 1)
Check 'Admin removes it' 'DELETE' "/api/approval-limits/$m2Id" $A $null @(204)
Check 'Removing it again is harmless' 'DELETE' "/api/approval-limits/$m2Id" $A $null @(204)

# ---- budgets ----
$b1 = Step 'Admin sets the budget of the first category on project A to 1,00,000' 'PUT' "/api/projects/$projA/budget/$catMat" $A @{ amount = 100000; reason = 'Initial budget' } @(200)
Assert 'The summary shows 1,00,000 allocated' (Near $b1.Json.allocated 100000)
$b2 = Step 'Admin sets the second category to 50,000' 'PUT' "/api/projects/$projA/budget/$catLab" $A @{ amount = 50000 } @(200)
Assert 'Allocated is now 1,50,000' (Near $b2.Json.allocated 150000)
Check 'Manager cannot set a budget' 'PUT' "/api/projects/$projA/budget/$catMat" $M @{ amount = 1000; reason = 'Not allowed' } @(403)
Check 'A negative budget is refused' 'PUT' "/api/projects/$projA/budget/$catMat" $A @{ amount = -5; reason = 'Negative' } @(400)
Check 'A budget with 3 decimals is refused' 'PUT' "/api/projects/$projA/budget/$catMat" $A @{ amount = 100.123; reason = 'Decimals' } @(400)
Check 'A total above the approved budget of the project is refused' 'PUT' "/api/projects/$projA/budget/$newCatId" $A @{ amount = 130000000; reason = 'Too much' } @(422)
Check 'A new budget of zero is refused' 'PUT' "/api/projects/$projA/budget/$newCatId" $A @{ amount = 0 } @(422)
Check 'An unknown category is refused: not found' 'PUT' "/api/projects/$projA/budget/999999999" $A @{ amount = 100 } @(404)
Check 'Changing a budget without the version is refused' 'PUT' "/api/projects/$projA/budget/$catMat" $A @{ amount = 120000; reason = 'Revised after tender' } @(422)

$sum0 = Step 'Admin reads the budget of project A' 'GET' "/api/projects/$projA/budget" $A $null @(200)
$matRow0 = @(AsList $sum0.Json.categories) | Where-Object { [long]$_.categoryId -eq $catMat } | Select-Object -First 1
Check 'Changing a budget without a reason is refused' 'PUT' "/api/projects/$projA/budget/$catMat" $A @{ amount = 110000; reason = ''; rowVersion = $matRow0.rowVersion } @(422)
Check 'Setting the same amount again is refused' 'PUT' "/api/projects/$projA/budget/$catMat" $A @{ amount = 100000; reason = 'Same amount'; rowVersion = $matRow0.rowVersion } @(422)
$b3 = Step 'Admin raises the first budget to 1,20,000 with a reason' 'PUT' "/api/projects/$projA/budget/$catMat" $A @{ amount = 120000; reason = 'Revised after tender'; rowVersion = $matRow0.rowVersion } @(200)
Assert 'Allocated is now 1,70,000' (Near $b3.Json.allocated 170000)
Check 'Changing it with the old version is refused (two people editing)' 'PUT' "/api/projects/$projA/budget/$catMat" $A @{ amount = 125000; reason = 'Stale version test'; rowVersion = $matRow0.rowVersion } @(409)
$rev = Step 'Admin reads the budget revisions' 'GET' "/api/projects/$projA/budget/revisions" $A $null @(200)
Assert 'There are 3 revisions (two first budgets and one change)' (@(AsList $rev.Json).Count -eq 3)
Check 'Manager 1 reads the budget of his project' 'GET' "/api/projects/$projA/budget" $M $null @(200)
Check 'Manager 1 reads its revisions' 'GET' "/api/projects/$projA/budget/revisions" $M $null @(200)
Check 'Manager 2 cannot read it: not found' 'GET' "/api/projects/$projA/budget" $M2 $null @(404)
Check 'Manager 1 cannot read the budget of manager 2''s project: not found' 'GET' "/api/projects/$projB/budget" $M $null @(404)

# ---- writing an expense ----
$exBody = @{ projectId = $projA; categoryId = $catMat; expenseDate = $today; amount = 4000; description = 'Cement transport'; vendor = 'ABC Transport'; paymentMode = 'Cash'; referenceNumber = "BILL-$run" }
$e1 = Step 'Manager 1 records an expense for his project' 'POST' '/api/expenses' $M $exBody @(201)
$e1Id = [long]$e1.Json.id
Assert 'The expense is a draft with a generated number' (([string]$e1.Json.status -eq 'Draft') -and ([string]$e1.Json.expenseNumber -like 'EX-*'))
Check 'An amount of zero is refused' 'POST' '/api/expenses' $M @{ projectId = $projA; categoryId = $catMat; expenseDate = $today; amount = 0; description = 'Zero'; paymentMode = 'Cash' } @(400)
Check 'A negative amount is refused' 'POST' '/api/expenses' $M @{ projectId = $projA; categoryId = $catMat; expenseDate = $today; amount = -5; description = 'Negative'; paymentMode = 'Cash' } @(400)
Check 'An amount with 3 decimals is refused' 'POST' '/api/expenses' $M @{ projectId = $projA; categoryId = $catMat; expenseDate = $today; amount = 100.123; description = 'Decimals'; paymentMode = 'Cash' } @(400)
Check 'An empty description is refused' 'POST' '/api/expenses' $M @{ projectId = $projA; categoryId = $catMat; expenseDate = $today; amount = 100; description = ''; paymentMode = 'Cash' } @(400)
Check 'A future date is refused' 'POST' '/api/expenses' $M @{ projectId = $projA; categoryId = $catMat; expenseDate = $tomorrow; amount = 100; description = 'Future'; paymentMode = 'Cash' } @(400)
Check 'No category is refused' 'POST' '/api/expenses' $M @{ projectId = $projA; categoryId = 0; expenseDate = $today; amount = 100; description = 'No category'; paymentMode = 'Cash' } @(400)
Check 'An unknown category is refused' 'POST' '/api/expenses' $M @{ projectId = $projA; categoryId = 999999999; expenseDate = $today; amount = 100; description = 'Unknown'; paymentMode = 'Cash' } @(422)
Check 'A manager cannot enter an expense older than 30 days' 'POST' '/api/expenses' $M @{ projectId = $projA; categoryId = $catMat; expenseDate = $old45; amount = 100; description = 'Too old'; paymentMode = 'Cash' } @(403)
Check 'Manager 1 cannot record an expense on manager 2''s project: not found' 'POST' '/api/expenses' $M @{ projectId = $projB; categoryId = $catMat; expenseDate = $today; amount = 100; description = 'Not mine'; paymentMode = 'Cash' } @(404)
Check 'Manager 1 opens his expense' 'GET' "/api/expenses/$e1Id" $M $null @(200)
Check 'Manager 2 cannot open it: not found' 'GET' "/api/expenses/$e1Id" $M2 $null @(404)
$m1l = Step 'Manager 1 lists expenses' 'GET' '/api/expenses?pageSize=100' $M $null @(200)
Assert 'Manager 1 sees his expense' (@(AsList $m1l.Json.items | ForEach-Object { [long]$_.id }) -contains $e1Id)
$m2l = Step 'Manager 2 lists expenses' 'GET' '/api/expenses?pageSize=100' $M2 $null @(200)
Assert 'Manager 2 does NOT see it' (@(AsList $m2l.Json.items | ForEach-Object { [long]$_.id }) -notcontains $e1Id)

$eg = Step 'Manager 1 opens the draft' 'GET' "/api/expenses/$e1Id" $M $null @(200)
$edit = @{ categoryId = $catMat; expenseDate = $today; amount = 4500; description = 'Cement transport (revised)'; vendor = 'ABC Transport'; paymentMode = 'Cash'; referenceNumber = "BILL-$run"; rowVersion = $eg.Json.rowVersion }
Check 'The admin cannot edit the manager''s draft (only the author can)' 'PUT' "/api/expenses/$e1Id" $A $edit @(403)
$upd = Step 'Manager edits his draft (4,000 becomes 4,500)' 'PUT' "/api/expenses/$e1Id" $M $edit @(200)
Assert 'The amount is now 4,500' (Near $upd.Json.amount 4500)
Check 'Editing with the old version is refused (two people editing)' 'PUT' "/api/expenses/$e1Id" $M $edit @(409)

# ---- the approval cycle ----
$sub = Step 'Manager 1 submits the expense' 'POST' "/api/expenses/$e1Id/submit" $M $null @(200)
Assert 'The expense is now submitted' ($sub.Json.status -eq 'Submitted')
Check 'A submitted expense cannot be edited' 'PUT' "/api/expenses/$e1Id" $M $edit @(422)
Check 'Manager 1 cannot approve his own expense (he has no limit yet)' 'POST' "/api/expenses/$e1Id/approve" $M @{ note = 'mine' } @(403)
Check 'Admin sets a limit of 10,000 for manager 1' 'PUT' "/api/approval-limits/$m1Id" $A @{ limit = 10000 } @(200)
$me1 = Step 'Manager 1 reads his approval right' 'GET' '/api/approval-limits/me' $M $null @(200)
Assert 'His limit is 10,000' (Near $me1.Json.limit 10000)
Check 'Even with a limit, he cannot approve his own expense' 'POST' "/api/expenses/$e1Id/approve" $M @{ note = 'still mine' } @(403)
Check 'Rejecting without a reason is refused' 'POST' "/api/expenses/$e1Id/reject" $A @{ note = '' } @(400)
$ap1 = Step 'Admin approves the expense' 'POST' "/api/expenses/$e1Id/approve" $A @{ note = 'Go ahead' } @(200)
Assert 'The expense is approved and not flagged as over budget' (($ap1.Json.status -eq 'Approved') -and ($ap1.Json.budgetOverridden -eq $false))
Check 'Approving it again is refused' 'POST' "/api/expenses/$e1Id/approve" $A @{ note = 'again' } @(422)
Check 'The author cannot cancel an approved expense' 'POST' "/api/expenses/$e1Id/cancel" $M @{ reason = 'I changed my mind' } @(403)
Check 'An approved expense cannot be discarded' 'DELETE' "/api/expenses/$e1Id" $M $null @(422)

# ---- over budget: refused, unless an admin overrides with a reason ----
$e2 = Step 'Manager 1 records a large expense (2,00,000 against a 1,20,000 budget)' 'POST' '/api/expenses' $M @{ projectId = $projA; categoryId = $catMat; expenseDate = $today; amount = 200000; description = 'Bulk cement order'; paymentMode = 'Bank' } @(201)
$e2Id = [long]$e2.Json.id
Check 'Manager 1 submits it' 'POST' "/api/expenses/$e2Id/submit" $M $null @(200)
$e2g = Step 'Admin opens it' 'GET' "/api/expenses/$e2Id" $A $null @(200)
Assert 'The expense shows that it would exceed the budget' (($e2g.Json.wouldExceedBudget -eq $true) -and ($e2g.Json.hasBudget -eq $true))
Check 'Approving it over budget is refused' 'POST' "/api/expenses/$e2Id/approve" $A @{ note = 'Go ahead' } @(422)
Check 'An override needs a reason of at least 5 characters' 'POST' "/api/expenses/$e2Id/approve" $A @{ note = 'ok'; overrideBudget = $true } @(422)
$ap2 = Step 'Admin approves it with the budget override and a reason' 'POST' "/api/expenses/$e2Id/approve" $A @{ note = 'Urgent purchase agreed with the owner'; overrideBudget = $true } @(200)
Assert 'It is approved and flagged as over budget' (($ap2.Json.status -eq 'Approved') -and ($ap2.Json.budgetOverridden -eq $true))
$sumOver = Step 'Admin reads the budget of project A' 'GET' "/api/projects/$projA/budget" $A $null @(200)
$matOver = @(AsList $sumOver.Json.categories) | Where-Object { [long]$_.categoryId -eq $catMat } | Select-Object -First 1
Assert 'The first category now shows approved 2,04,500 and remaining -84,500' ((Near $matOver.approved 204500) -and (Near $matOver.remaining -84500))
Check 'A budget below what is already approved is refused' 'PUT' "/api/projects/$projA/budget/$catMat" $A @{ amount = 100000; reason = 'Trying to cut it'; rowVersion = $matOver.rowVersion } @(422)
Check 'Cancelling without a reason is refused' 'POST' "/api/expenses/$e2Id/cancel" $A @{ reason = '' } @(400)
Check 'The admin cancels the approved over-budget expense' 'POST' "/api/expenses/$e2Id/cancel" $A @{ reason = 'The order was reduced' } @(200)

# ---- approval limits at work: the admin writes, manager 1 decides ----
$e3 = Step 'The admin records an expense of 8,000 (second category)' 'POST' '/api/expenses' $A @{ projectId = $projA; categoryId = $catLab; expenseDate = $today; amount = 8000; description = 'Weekly wages'; paymentMode = 'Cash' } @(201)
$e3Id = [long]$e3.Json.id
Check 'The admin submits it' 'POST' "/api/expenses/$e3Id/submit" $A $null @(200)
$e3m = Step 'Manager 1 opens it' 'GET' "/api/expenses/$e3Id" $M $null @(200)
Assert 'The screen can offer approve: inside his limit, not his own' (($e3m.Json.canDecide -eq $true) -and ($e3m.Json.canOverride -eq $false))
$ap3 = Step 'Manager 1 approves 8,000 (his limit is 10,000)' 'POST' "/api/expenses/$e3Id/approve" $M @{ note = 'Checked on site' } @(200)
Assert 'It is approved' ($ap3.Json.status -eq 'Approved')

$e4 = Step 'The admin records an expense of 15,000' 'POST' '/api/expenses' $A @{ projectId = $projA; categoryId = $catLab; expenseDate = $today; amount = 15000; description = 'Wages with overtime'; paymentMode = 'Bank' } @(201)
$e4Id = [long]$e4.Json.id
Check 'The admin submits it' 'POST' "/api/expenses/$e4Id/submit" $A $null @(200)
$e4m = Step 'Manager 1 opens it' 'GET' "/api/expenses/$e4Id" $M $null @(200)
Assert 'The screen knows why he cannot approve: above his limit' (($e4m.Json.canDecide -eq $false) -and ([string]$e4m.Json.cannotDecideReason -like '*limit*'))
Check 'Manager 1 cannot approve 15,000 (above his limit)' 'POST' "/api/expenses/$e4Id/approve" $M @{ note = 'too much' } @(403)
Check 'Manager 2 cannot decide on project A: not found' 'POST' "/api/expenses/$e4Id/approve" $M2 @{ note = 'not mine' } @(404)
Check 'The author (even an admin) cannot approve his own expense' 'POST' "/api/expenses/$e4Id/approve" $A @{ note = 'mine' } @(403)
Check 'Admin raises the limit of manager 1 to 20,000' 'PUT' "/api/approval-limits/$m1Id" $A @{ limit = 20000 } @(200)
Check 'Manager 1 now approves 15,000' 'POST' "/api/expenses/$e4Id/approve" $M @{ note = 'Within my new limit' } @(200)

# ---- reject, reopen, discard, cancel ----
$e5 = Step 'Manager 1 records an expense that will be rejected' 'POST' '/api/expenses' $M @{ projectId = $projA; categoryId = $catLab; expenseDate = $today; amount = 1000; description = 'Tea and snacks'; paymentMode = 'Cash' } @(201)
$e5Id = [long]$e5.Json.id
Check 'Manager 1 submits it' 'POST' "/api/expenses/$e5Id/submit" $M $null @(200)
$rj = Step 'Admin rejects it with a reason' 'POST' "/api/expenses/$e5Id/reject" $A @{ note = 'Receipt is missing' } @(200)
Assert 'The expense is rejected, with the note' (($rj.Json.status -eq 'Rejected') -and ([string]$rj.Json.decisionNote -eq 'Receipt is missing'))
Check 'Manager 2 cannot reopen it: not found' 'POST' "/api/expenses/$e5Id/reopen" $M2 $null @(404)
$ro = Step 'Manager 1 reopens the rejected expense' 'POST' "/api/expenses/$e5Id/reopen" $M $null @(200)
Assert 'The expense is a draft again' ($ro.Json.status -eq 'Draft')
Check 'Manager 1 discards the draft' 'DELETE' "/api/expenses/$e5Id" $M $null @(204)
Check 'The discarded draft is gone' 'GET' "/api/expenses/$e5Id" $M $null @(404)

$e6 = Step 'Manager 1 records an expense he will cancel himself' 'POST' '/api/expenses' $M @{ projectId = $projA; categoryId = $catLab; expenseDate = $today; amount = 700; description = 'Raised by mistake'; paymentMode = 'Cash' } @(201)
$e6Id = [long]$e6.Json.id
Check 'Cancelling a draft is refused (a draft is discarded)' 'POST' "/api/expenses/$e6Id/cancel" $M @{ reason = 'It is only a draft' } @(422)
Check 'Manager 1 submits it' 'POST' "/api/expenses/$e6Id/submit" $M $null @(200)
Check 'Cancelling without a reason is refused' 'POST' "/api/expenses/$e6Id/cancel" $M @{ reason = '' } @(400)
$cn = Step 'The author cancels his submitted expense' 'POST' "/api/expenses/$e6Id/cancel" $M @{ reason = 'Raised by mistake' } @(200)
Assert 'The expense is now cancelled' ($cn.Json.status -eq 'Cancelled')
Check 'A cancelled expense cannot be submitted' 'POST' "/api/expenses/$e6Id/submit" $M $null @(422)

# ---- the "waiting for me" list ----
$e7 = Step 'Manager 1 records an expense of 900' 'POST' '/api/expenses' $M @{ projectId = $projA; categoryId = $catLab; expenseDate = $today; amount = 900; description = 'Site tools'; paymentMode = 'Upi' } @(201)
$e7Id = [long]$e7.Json.id
Check 'Manager 1 submits it' 'POST' "/api/expenses/$e7Id/submit" $M $null @(200)
$aw = Step 'Admin lists what is waiting for him' 'GET' '/api/expenses?awaitingMe=true&pageSize=100' $A $null @(200)
Assert 'The admin sees the submitted expense of the manager' (@(AsList $aw.Json.items | ForEach-Object { [long]$_.id }) -contains $e7Id)
$awm = Step 'Manager 1 lists what is waiting for him' 'GET' '/api/expenses?awaitingMe=true&pageSize=100' $M $null @(200)
Assert 'Manager 1 does NOT see his own expense as waiting for him' (@(AsList $awm.Json.items | ForEach-Object { [long]$_.id }) -notcontains $e7Id)
Check 'Admin approves it' 'POST' "/api/expenses/$e7Id/approve" $A @{ note = '' } @(200)

# ---- a switched-off category ----
Check 'Admin switches the new category off' 'POST' "/api/expense-categories/$newCatId/deactivate" $A $null @(204)
Check 'An expense in a switched-off category is refused' 'POST' '/api/expenses' $M @{ projectId = $projA; categoryId = $newCatId; expenseDate = $today; amount = 100; description = 'Switched-off category'; paymentMode = 'Cash' } @(422)
Check 'Admin switches it on again' 'POST' "/api/expense-categories/$newCatId/activate" $A $null @(204)

# ---- lists and filters ----
Check 'Admin lists all expenses' 'GET' '/api/expenses?pageSize=100' $A $null @(200)
Check 'Admin filters by project, category, status and dates' 'GET' "/api/expenses?projectId=$projA&categoryId=$catLab&status=Approved&from=$today&to=$today" $A $null @(200)
Check 'A date range that ends before it starts is refused' 'GET' "/api/expenses?from=$today&to=$old45" $A $null @(400)
Check 'Manager 1 cannot filter by manager 2''s project: not found' 'GET' "/api/expenses?projectId=$projB" $M $null @(404)

# ---- the budget after all of it ----
$sumEnd = Step 'Admin reads the budget of project A' 'GET' "/api/projects/$projA/budget" $A $null @(200)
$mRow = @(AsList $sumEnd.Json.categories) | Where-Object { [long]$_.categoryId -eq $catMat } | Select-Object -First 1
$lRow = @(AsList $sumEnd.Json.categories) | Where-Object { [long]$_.categoryId -eq $catLab } | Select-Object -First 1
Assert 'First category: budget 1,20,000, approved 4,500, remaining 1,15,500' ((Near $mRow.budget 120000) -and (Near $mRow.approved 4500) -and (Near $mRow.remaining 115500))
Assert 'Second category: budget 50,000, approved 23,900 (8,000 + 15,000 + 900), remaining 26,100' ((Near $lRow.budget 50000) -and (Near $lRow.approved 23900) -and (Near $lRow.remaining 26100))
Assert 'Totals: approved 28,400, nothing waiting' ((Near $sumEnd.Json.totalApproved 28400) -and (Near $sumEnd.Json.totalPending 0))

# ---- leave the limit of manager 1 as in the dummy data ----
Check 'Admin sets the limit of manager 1 to 25,000 (as in the dummy data)' 'PUT' "/api/approval-limits/$m1Id" $A @{ limit = 25000 } @(200)

# ------------------------------------------------------------ 10f. supplier bills (matched to what was received) and payments

Section '10f. Supplier bills, the three-way match and payments'

$billBody = @{ supplierInvoiceNumber = "INV-$run-1"; billDate = $today; notes = 'Cement, first lot'; lines = @(@{ purchaseOrderLineId = $cLine; quantity = 30; unitPrice = 400 }) }

# ---- who may see supplier money ----
Check 'Manager cannot read the bills' 'GET' '/api/supplier-bills' $M $null @(403)
Check 'Manager cannot record a bill' 'POST' "/api/purchase-orders/$po1Id/supplier-bills" $M $billBody @(403)
Check 'Manager cannot read the payments' 'GET' '/api/supplier-payments' $M $null @(403)
Check 'Manager cannot read the payables' 'GET' '/api/supplier-bills/payables' $M $null @(403)

# ---- what can be billed ----
$bl = Step 'Admin reads what can be billed on the order' 'GET' "/api/purchase-orders/$po1Id/billable-lines" $A $null @(200)
$bcRow = (@(AsList $bl.Json) | Where-Object { [long]$_.purchaseOrderLineId -eq $cLine })[0]
$bsRow = (@(AsList $bl.Json) | Where-Object { [long]$_.purchaseOrderLineId -eq $sLine })[0]
Assert 'Cement: 50 received, nothing billed, 50 can be billed. Steel: nothing received, 0 can be billed' (($bcRow.receivedQuantity -eq 50) -and ($bcRow.billableQuantity -eq 50) -and ($bsRow.billableQuantity -eq 0))

# ---- refusals before the first bill ----
Check 'A bill with no invoice number is refused' 'POST' "/api/purchase-orders/$po1Id/supplier-bills" $A @{ supplierInvoiceNumber = ''; billDate = $today; lines = @(@{ purchaseOrderLineId = $cLine; quantity = 1; unitPrice = 400 }) } @(400)
Check 'A bill with no lines is refused' 'POST' "/api/purchase-orders/$po1Id/supplier-bills" $A @{ supplierInvoiceNumber = "INV-$run-x"; billDate = $today; lines = @() } @(400)
Check 'A quantity of zero is refused' 'POST' "/api/purchase-orders/$po1Id/supplier-bills" $A @{ supplierInvoiceNumber = "INV-$run-x"; billDate = $today; lines = @(@{ purchaseOrderLineId = $cLine; quantity = 0; unitPrice = 400 }) } @(400)
Check 'A negative price is refused' 'POST' "/api/purchase-orders/$po1Id/supplier-bills" $A @{ supplierInvoiceNumber = "INV-$run-x"; billDate = $today; lines = @(@{ purchaseOrderLineId = $cLine; quantity = 1; unitPrice = -1 }) } @(400)
Check 'A bill dated in the future is refused' 'POST' "/api/purchase-orders/$po1Id/supplier-bills" $A @{ supplierInvoiceNumber = "INV-$run-x"; billDate = $tomorrow; lines = @(@{ purchaseOrderLineId = $cLine; quantity = 1; unitPrice = 400 }) } @(400)
Check 'A due date before the bill date is refused' 'POST' "/api/purchase-orders/$po1Id/supplier-bills" $A @{ supplierInvoiceNumber = "INV-$run-x"; billDate = $today; dueDate = $yesterday; lines = @(@{ purchaseOrderLineId = $cLine; quantity = 1; unitPrice = 400 }) } @(400)
Check 'The same order line twice in one bill is refused' 'POST' "/api/purchase-orders/$po1Id/supplier-bills" $A @{ supplierInvoiceNumber = "INV-$run-x"; billDate = $today; lines = @(@{ purchaseOrderLineId = $cLine; quantity = 1; unitPrice = 400 }, @{ purchaseOrderLineId = $cLine; quantity = 2; unitPrice = 400 }) } @(400)
Check 'A bill dated before the order is refused' 'POST' "/api/purchase-orders/$po1Id/supplier-bills" $A @{ supplierInvoiceNumber = "INV-$run-x"; billDate = $yesterday; lines = @(@{ purchaseOrderLineId = $cLine; quantity = 1; unitPrice = 400 }) } @(422)
Check 'A bill on a cancelled order is refused' 'POST' "/api/purchase-orders/$po2Id/supplier-bills" $A $billBody @(422)
$po6 = Step 'Admin creates a draft order for the bill test' 'POST' "/api/purchase-requests/$pr1Id/purchase-orders" $A @{ supplierId = $supAId; paymentTermsDays = 30; lines = @(@{ purchaseRequestLineId = $cementLine; quantity = 5; unitPrice = 415; taxPercent = 18 }) } @(201)
$po6Id = [long]$po6.Json.id
Check 'A bill on a draft order is refused' 'POST' "/api/purchase-orders/$po6Id/supplier-bills" $A $billBody @(422)
Check 'Admin discards the draft order' 'DELETE' "/api/purchase-orders/$po6Id" $A $null @(204)
Check 'A line of another order is refused' 'POST' "/api/purchase-orders/$po1Id/supplier-bills" $A @{ supplierInvoiceNumber = "INV-$run-x"; billDate = $today; lines = @(@{ purchaseOrderLineId = 999999999; quantity = 1; unitPrice = 400 }) } @(422)

# ---- the match: only what was received, at no more than the order price ----
Check 'Billing steel that was never received is refused' 'POST' "/api/purchase-orders/$po1Id/supplier-bills" $A @{ supplierInvoiceNumber = "INV-$run-x"; billDate = $today; lines = @(@{ purchaseOrderLineId = $sLine; quantity = 1; unitPrice = 66 }) } @(422)
Check 'Billing 51 bags when 50 were received is refused' 'POST' "/api/purchase-orders/$po1Id/supplier-bills" $A @{ supplierInvoiceNumber = "INV-$run-x"; billDate = $today; lines = @(@{ purchaseOrderLineId = $cLine; quantity = 51; unitPrice = 400 }) } @(422)
Check 'Billing above the order price (401 against 400) is refused' 'POST' "/api/purchase-orders/$po1Id/supplier-bills" $A @{ supplierInvoiceNumber = "INV-$run-x"; billDate = $today; lines = @(@{ purchaseOrderLineId = $cLine; quantity = 1; unitPrice = 401 }) } @(422)
Check 'Half a bag is refused (bags have no decimals)' 'POST' "/api/purchase-orders/$po1Id/supplier-bills" $A @{ supplierInvoiceNumber = "INV-$run-x"; billDate = $today; lines = @(@{ purchaseOrderLineId = $cLine; quantity = 2.5; unitPrice = 400 }) } @(422)

# ---- the first bill ----
$b1 = Step 'Admin records the first bill (30 bags at 400)' 'POST' "/api/purchase-orders/$po1Id/supplier-bills" $A $billBody @(201)
$b1Id = [long]$b1.Json.id
Assert 'The bill is a draft with a generated number and totals 14,160.00 (12,000 + 18 percent GST)' (([string]$b1.Json.status -eq 'Draft') -and ([string]$b1.Json.billNumber -like 'BL-*') -and (Near $b1.Json.grandTotal 14160.00))
Assert 'The due date follows the order''s payment terms (15 days)' ((D $b1.Json.dueDate) -eq (IstDate 15))
Check 'The same supplier invoice number again is refused' 'POST' "/api/purchase-orders/$po1Id/supplier-bills" $A $billBody @(409)
Check 'Billing 21 more bags is refused (30 + 21 is more than the 50 received)' 'POST' "/api/purchase-orders/$po1Id/supplier-bills" $A @{ supplierInvoiceNumber = "INV-$run-2"; billDate = $today; lines = @(@{ purchaseOrderLineId = $cLine; quantity = 21; unitPrice = 400 }) } @(422)
$b2 = Step 'Admin records a second bill (20 bags at a lower price of 395)' 'POST' "/api/purchase-orders/$po1Id/supplier-bills" $A @{ supplierInvoiceNumber = "INV-$run-2"; billDate = $today; lines = @(@{ purchaseOrderLineId = $cLine; quantity = 20; unitPrice = 395 }) } @(201)
$b2Id = [long]$b2.Json.id
Assert 'The second bill totals 9,322.00 (7,900 + 18 percent GST)' (Near $b2.Json.grandTotal 9322.00)
Check 'All 50 bags are now on bills: one more is refused' 'POST' "/api/purchase-orders/$po1Id/supplier-bills" $A @{ supplierInvoiceNumber = "INV-$run-9"; billDate = $today; lines = @(@{ purchaseOrderLineId = $cLine; quantity = 1; unitPrice = 400 }) } @(422)

# ---- edit the draft ----
$g1 = Step 'Admin opens the draft bill' 'GET' "/api/supplier-bills/$b1Id" $A $null @(200)
$editBody = @{ supplierInvoiceNumber = "INV-$run-1"; billDate = $today; notes = 'Cement, first lot (corrected)'; lines = @(@{ purchaseOrderLineId = $cLine; quantity = 25; unitPrice = 400 }); rowVersion = $g1.Json.rowVersion }
$upd = Step 'Admin edits the draft (30 bags become 25)' 'PUT' "/api/supplier-bills/$b1Id" $A $editBody @(200)
Assert 'The bill now totals 11,800.00 (10,000 + 18 percent GST)' (Near $upd.Json.grandTotal 11800.00)
Check 'Editing with the old version is refused (two people editing)' 'PUT' "/api/supplier-bills/$b1Id" $A $editBody @(409)

# ---- post ----
Check 'Manager cannot post a bill' 'POST' "/api/supplier-bills/$b1Id/post" $M $null @(403)
$ps = Step 'Admin posts the first bill' 'POST' "/api/supplier-bills/$b1Id/post" $A $null @(200)
Assert 'The bill is now posted, with all 11,800.00 outstanding' (($ps.Json.status -eq 'Posted') -and (Near $ps.Json.outstanding 11800.00))
Check 'Posting it again is refused' 'POST' "/api/supplier-bills/$b1Id/post" $A $null @(422)
$g1 = Step 'Admin reads the bill' 'GET' "/api/supplier-bills/$b1Id" $A $null @(200)
$editBody.rowVersion = $g1.Json.rowVersion
Check 'A posted bill cannot be edited' 'PUT' "/api/supplier-bills/$b1Id" $A $editBody @(422)
Check 'A posted bill cannot be discarded' 'DELETE' "/api/supplier-bills/$b1Id" $A $null @(422)

# ---- payments ----
$payKey = [guid]::NewGuid().ToString()
$pay1Body = @{ amount = 5000; paymentDate = $today; mode = 'Bank'; referenceNumber = "UTR-$run"; idempotencyKey = $payKey }
Check 'A draft bill cannot be paid' 'POST' "/api/supplier-bills/$b2Id/payments" $A @{ amount = 100; paymentDate = $today; mode = 'Cash' } @(422)
Check 'A payment of zero is refused' 'POST' "/api/supplier-bills/$b1Id/payments" $A @{ amount = 0; paymentDate = $today; mode = 'Cash' } @(400)
Check 'A negative payment is refused' 'POST' "/api/supplier-bills/$b1Id/payments" $A @{ amount = -5; paymentDate = $today; mode = 'Cash' } @(400)
Check 'A payment with 3 decimals is refused' 'POST' "/api/supplier-bills/$b1Id/payments" $A @{ amount = 100.123; paymentDate = $today; mode = 'Cash' } @(400)
Check 'A payment dated in the future is refused' 'POST' "/api/supplier-bills/$b1Id/payments" $A @{ amount = 100; paymentDate = $tomorrow; mode = 'Cash' } @(400)
Check 'A payment dated before the bill is refused' 'POST' "/api/supplier-bills/$b1Id/payments" $A @{ amount = 100; paymentDate = $yesterday; mode = 'Cash' } @(422)
Check 'Paying more than is owed is refused (11,800.01)' 'POST' "/api/supplier-bills/$b1Id/payments" $A @{ amount = 11800.01; paymentDate = $today; mode = 'Bank' } @(422)
Check 'Manager cannot pay a bill' 'POST' "/api/supplier-bills/$b1Id/payments" $M $pay1Body @(403)
$p1 = Step 'Admin pays 5,000 by bank transfer' 'POST' "/api/supplier-bills/$b1Id/payments" $A $pay1Body @(201)
$p1Id = [long]$p1.Json.id
Assert 'The payment has a generated number' ([string]$p1.Json.paymentNumber -like 'PY-*')
$g1 = Step 'Admin reads the bill' 'GET' "/api/supplier-bills/$b1Id" $A $null @(200)
Assert 'The bill is partly paid: 5,000 paid and 6,800 still owed' (($g1.Json.status -eq 'PartiallyPaid') -and (Near $g1.Json.paidAmount 5000) -and (Near $g1.Json.outstanding 6800))
$p1again = Step 'The same request key again returns the same payment and posts nothing new' 'POST' "/api/supplier-bills/$b1Id/payments" $A $pay1Body @(200)
$g1 = Step 'Admin reads the bill' 'GET' "/api/supplier-bills/$b1Id" $A $null @(200)
Assert 'It is the same payment and the bill still shows 5,000 paid' (([long]$p1again.Json.id -eq $p1Id) -and (Near $g1.Json.paidAmount 5000))
Check 'Paying 6,800.01 when 6,800 is owed is refused' 'POST' "/api/supplier-bills/$b1Id/payments" $A @{ amount = 6800.01; paymentDate = $today; mode = 'Cash' } @(422)
$p2 = Step 'Admin pays the rest (6,800) in cash' 'POST' "/api/supplier-bills/$b1Id/payments" $A @{ amount = 6800; paymentDate = $today; mode = 'Cash'; notes = 'Final settlement' } @(201)
$p2Id = [long]$p2.Json.id
$g1 = Step 'Admin reads the bill' 'GET' "/api/supplier-bills/$b1Id" $A $null @(200)
Assert 'The bill is now fully paid with nothing owed, and shows both payments' (($g1.Json.status -eq 'Paid') -and (Near $g1.Json.outstanding 0) -and (@(AsList $g1.Json.payments).Count -eq 2))
Check 'A paid bill cannot be paid again' 'POST' "/api/supplier-bills/$b1Id/payments" $A @{ amount = 1; paymentDate = $today; mode = 'Cash' } @(422)
Check 'Admin opens a payment' 'GET' "/api/supplier-payments/$p1Id" $A $null @(200)

# ---- cancel payments and the bill ----
Check 'Cancelling a payment without a reason is refused' 'POST' "/api/supplier-payments/$p2Id/cancel" $A @{ reason = '' } @(400)
Check 'Manager cannot cancel a payment' 'POST' "/api/supplier-payments/$p2Id/cancel" $M @{ reason = 'I would like to cancel it' } @(403)
$cp2 = Step 'Admin cancels the second payment' 'POST' "/api/supplier-payments/$p2Id/cancel" $A @{ reason = 'Paid to the wrong account' } @(200)
Assert 'The payment is cancelled' ($cp2.Json.status -eq 'Cancelled')
$g1 = Step 'Admin reads the bill' 'GET' "/api/supplier-bills/$b1Id" $A $null @(200)
Assert 'The bill is partly paid again (5,000 paid, 6,800 owed)' (($g1.Json.status -eq 'PartiallyPaid') -and (Near $g1.Json.paidAmount 5000) -and (Near $g1.Json.outstanding 6800))
Check 'Cancelling the same payment twice is refused' 'POST' "/api/supplier-payments/$p2Id/cancel" $A @{ reason = 'Trying a second time' } @(422)
Check 'A bill with payments cannot be cancelled' 'POST' "/api/supplier-bills/$b1Id/cancel" $A @{ reason = 'Cancelling a paid bill' } @(422)
Check 'Admin cancels the first payment as well' 'POST' "/api/supplier-payments/$p1Id/cancel" $A @{ reason = 'The bank rejected the transfer' } @(200)
$g1 = Step 'Admin reads the bill' 'GET' "/api/supplier-bills/$b1Id" $A $null @(200)
Assert 'The bill is posted again with nothing paid' (($g1.Json.status -eq 'Posted') -and (Near $g1.Json.paidAmount 0))
Check 'Cancelling a bill without a reason is refused' 'POST' "/api/supplier-bills/$b1Id/cancel" $A @{ reason = '' } @(400)
$cb = Step 'Admin cancels the first bill' 'POST' "/api/supplier-bills/$b1Id/cancel" $A @{ reason = 'The supplier sent a corrected invoice' } @(200)
Assert 'The bill is cancelled' ($cb.Json.status -eq 'Cancelled')
Check 'A cancelled bill cannot be paid' 'POST' "/api/supplier-bills/$b1Id/payments" $A @{ amount = 100; paymentDate = $today; mode = 'Cash' } @(422)
Check 'A cancelled bill cannot be posted' 'POST' "/api/supplier-bills/$b1Id/post" $A $null @(422)

# ---- a cancelled bill frees its quantity and its supplier invoice number ----
$bl2 = Step 'Admin reads what can be billed again' 'GET' "/api/purchase-orders/$po1Id/billable-lines" $A $null @(200)
$bcRow2 = (@(AsList $bl2.Json) | Where-Object { [long]$_.purchaseOrderLineId -eq $cLine })[0]
Assert 'The cancelled bill freed its 25 bags: 30 can be billed (only the 20 on the second bill remain)' ($bcRow2.billableQuantity -eq 30)
Check 'Billing 31 bags is refused' 'POST' "/api/purchase-orders/$po1Id/supplier-bills" $A @{ supplierInvoiceNumber = "INV-$run-3"; billDate = $today; lines = @(@{ purchaseOrderLineId = $cLine; quantity = 31; unitPrice = 400 }) } @(422)
$b3 = Step 'Admin records a new bill that reuses the invoice number of the cancelled one' 'POST' "/api/purchase-orders/$po1Id/supplier-bills" $A @{ supplierInvoiceNumber = "INV-$run-1"; billDate = $today; lines = @(@{ purchaseOrderLineId = $cLine; quantity = 30; unitPrice = 400 }) } @(201)
$b3Id = [long]$b3.Json.id
Check 'Admin posts it' 'POST' "/api/supplier-bills/$b3Id/post" $A $null @(200)

# ---- payables and lists ----
$pb = Step 'Admin reads the payables' 'GET' '/api/supplier-bills/payables' $A $null @(200)
$rowB = @(AsList $pb.Json.suppliers) | Where-Object { [long]$_.supplierId -eq $supBId } | Select-Object -First 1
Assert 'Supplier B owes 14,160.00 on 1 open bill (the other bill is still a draft)' (($null -ne $rowB) -and ($rowB.openBills -eq 1) -and (Near $rowB.outstanding 14160.00))
Assert 'The totals include supplier B' ([decimal]$pb.Json.totalOutstanding -ge 14160)
Check 'Admin lists the bills of supplier B' 'GET' "/api/supplier-bills?supplierId=$supBId&status=Posted&pageSize=100" $A $null @(200)
Check 'Admin lists the overdue bills' 'GET' '/api/supplier-bills?overdue=true&pageSize=100' $A $null @(200)
Check 'A date range that ends before it starts is refused' 'GET' "/api/supplier-bills?from=$today&to=$monthAgo" $A $null @(400)
Check 'Admin lists the payments of the first bill' 'GET' "/api/supplier-payments?billId=$b1Id" $A $null @(200)
Check 'Manager 1 cannot filter bills by manager 2''s project' 'GET' "/api/supplier-bills?projectId=$projB" $M $null @(403)

# ---- a receipt cannot be cancelled once its goods are billed ----
$po5 = Step 'Admin creates an order for 20 bags' 'POST' "/api/purchase-requests/$pr1Id/purchase-orders" $A @{ supplierId = $supAId; paymentTermsDays = 30; lines = @(@{ purchaseRequestLineId = $cementLine; quantity = 20; unitPrice = 415; taxPercent = 18 }) } @(201)
$po5Id = [long]$po5.Json.id
$po5Line = [long](PoLine $po5.Json $matId).id
Check 'Admin approves it' 'POST' "/api/purchase-orders/$po5Id/approve" $A $null @(200)
$gr5 = Step 'Manager receives the 20 bags' 'POST' "/api/purchase-orders/$po5Id/goods-receipts" $M @{ locationId = $siteAId; receiptDate = $today; lines = @(@{ purchaseOrderLineId = $po5Line; acceptedQuantity = 20; rejectedQuantity = 0 }) } @(201)
$gr5Id = [long]$gr5.Json.id
$b5 = Step 'Admin bills 15 of the 20 bags' 'POST' "/api/purchase-orders/$po5Id/supplier-bills" $A @{ supplierInvoiceNumber = "INV-$run-5"; billDate = $today; lines = @(@{ purchaseOrderLineId = $po5Line; quantity = 15; unitPrice = 415 }) } @(201)
$b5Id = [long]$b5.Json.id
Check 'The receipt cannot be cancelled while its goods are billed' 'POST' "/api/goods-receipts/$gr5Id/cancel" $A @{ reason = 'Cancelling the delivery' } @(422)
Check 'Admin discards the draft bill' 'DELETE' "/api/supplier-bills/$b5Id" $A $null @(204)
Check 'Now the receipt can be cancelled' 'POST' "/api/goods-receipts/$gr5Id/cancel" $A @{ reason = 'Cancelling the delivery' } @(200)
Check 'Admin cancels the order' 'POST' "/api/purchase-orders/$po5Id/cancel" $A @{ reason = 'Test finished, order not needed' } @(200)

# ------------------------------------------------------------ 10g. client invoices and receipts

Section '10g. Client invoices and client receipts (money coming in)'

$nextMonth = IstDate 30

# ---- who may see client invoices ----
Check 'Manager cannot list client invoices' 'GET' '/api/client-invoices' $M $null @(403)
Check 'Manager cannot record a client invoice' 'POST' '/api/client-invoices' $M @{ projectId = $projA; invoiceDate = $today; amount = 100000; taxPercent = 18; description = 'Test' } @(403)
Check 'Manager cannot read receivables' 'GET' '/api/client-invoices/receivables' $M $null @(403)

# ---- create and validate ----
$invBody = @{ projectId = $projA; invoiceDate = $today; dueDate = $nextMonth; amount = 500000; taxPercent = 18; description = 'Structural frame, floor 2 completed'; clientReferenceNumber = "PO-CLIENT-$run" }
Check 'A future invoice date is refused' 'POST' '/api/client-invoices' $A @{ projectId = $projA; invoiceDate = $tomorrow; amount = 100000; taxPercent = 18; description = 'Future' } @(400)
Check 'Due date before invoice date is refused' 'POST' '/api/client-invoices' $A @{ projectId = $projA; invoiceDate = $today; dueDate = $yesterday; amount = 100000; taxPercent = 18; description = 'Bad date' } @(400)
Check 'A zero amount is refused' 'POST' '/api/client-invoices' $A @{ projectId = $projA; invoiceDate = $today; amount = 0; taxPercent = 18; description = 'Zero' } @(400)
Check 'A negative amount is refused' 'POST' '/api/client-invoices' $A @{ projectId = $projA; invoiceDate = $today; amount = -1; taxPercent = 18; description = 'Negative' } @(400)
Check 'An amount with 3 decimals is refused' 'POST' '/api/client-invoices' $A @{ projectId = $projA; invoiceDate = $today; amount = 100.123; taxPercent = 18; description = 'Decimals' } @(400)
Check 'GST of 101 is refused' 'POST' '/api/client-invoices' $A @{ projectId = $projA; invoiceDate = $today; amount = 100000; taxPercent = 101; description = 'Bad tax' } @(400)
Check 'An empty description is refused' 'POST' '/api/client-invoices' $A @{ projectId = $projA; invoiceDate = $today; amount = 100000; taxPercent = 18; description = '' } @(400)
Check 'Manager 1 cannot create client invoices' 'POST' '/api/client-invoices' $M @{ projectId = $projB; invoiceDate = $today; amount = 100000; taxPercent = 18; description = 'Wrong project' } @(403)
$inv1 = Step 'Admin creates a client invoice for project A' 'POST' '/api/client-invoices' $A $invBody @(201)
$inv1Id = [long]$inv1.Json.id
Assert 'The invoice is a draft with a generated number and the right total (5,00,000 + 18 percent = 5,90,000)' (([string]$inv1.Json.status -eq 'Draft') -and ([string]$inv1.Json.invoiceNumber -like 'CI-*') -and (Near $inv1.Json.totalAmount 590000))

# ---- edit the draft ----
$ig = Step 'Admin opens the draft invoice' 'GET' "/api/client-invoices/$inv1Id" $A $null @(200)
$invEdit = @{ projectId = $projA; invoiceDate = $today; dueDate = $nextMonth; amount = 600000; taxPercent = 18; description = 'Structural frame, revised'; rowVersion = $ig.Json.rowVersion }
$upd = Step 'Admin edits the draft (5,00,000 becomes 6,00,000)' 'PUT' "/api/client-invoices/$inv1Id" $A $invEdit @(200)
Assert 'The invoice now totals 7,08,000' (Near $upd.Json.totalAmount 708000)
Check 'Editing with the old version is refused' 'PUT' "/api/client-invoices/$inv1Id" $A $invEdit @(409)

# ---- post ----
$po = Step 'Admin posts the invoice' 'POST' "/api/client-invoices/$inv1Id/post" $A $null @(200)
Assert 'The invoice is posted with 7,08,000 outstanding' (($po.Json.status -eq 'Posted') -and (Near $po.Json.outstanding 708000))
Check 'Posting it again is refused' 'POST' "/api/client-invoices/$inv1Id/post" $A $null @(422)
$ig = Step 'Admin reads it' 'GET' "/api/client-invoices/$inv1Id" $A $null @(200)
$invEdit.rowVersion = $ig.Json.rowVersion
Check 'A posted invoice cannot be edited' 'PUT' "/api/client-invoices/$inv1Id" $A $invEdit @(422)
Check 'A posted invoice cannot be discarded' 'DELETE' "/api/client-invoices/$inv1Id" $A $null @(422)

# ---- receipts ----
$rcvKey = [guid]::NewGuid().ToString()
$rcvBody = @{ amount = 300000; receiptDate = $today; paymentMode = 'Bank'; referenceNumber = "NEFT-$run"; idempotencyKey = $rcvKey }
Check 'A receipt of zero is refused' 'POST' "/api/client-invoices/$inv1Id/receipts" $A @{ amount = 0; receiptDate = $today; paymentMode = 'Cash' } @(400)
Check 'A future receipt date is refused' 'POST' "/api/client-invoices/$inv1Id/receipts" $A @{ amount = 100; receiptDate = $tomorrow; paymentMode = 'Cash' } @(400)
Check 'A receipt before the invoice date is refused' 'POST' "/api/client-invoices/$inv1Id/receipts" $A @{ amount = 100; receiptDate = $yesterday; paymentMode = 'Cash' } @(422)
Check 'A receipt of more than outstanding is refused (7,08,000.01)' 'POST' "/api/client-invoices/$inv1Id/receipts" $A @{ amount = 708000.01; receiptDate = $today; paymentMode = 'Bank' } @(422)
Check 'Manager cannot record a client receipt' 'POST' "/api/client-invoices/$inv1Id/receipts" $M $rcvBody @(403)
$rcv1 = Step 'Admin records a receipt of 3,00,000' 'POST' "/api/client-invoices/$inv1Id/receipts" $A $rcvBody @(201)
$rcv1Id = [long]$rcv1.Json.id
Assert 'The receipt has a generated number' ([string]$rcv1.Json.receiptNumber -like 'CR-*')
$ig = Step 'Admin reads the invoice' 'GET' "/api/client-invoices/$inv1Id" $A $null @(200)
Assert 'The invoice is partly received: 3,00,000 received and 4,08,000 outstanding' (($ig.Json.status -eq 'PartiallyReceived') -and (Near $ig.Json.receivedAmount 300000) -and (Near $ig.Json.outstanding 408000))
$rcv1again = Step 'The same request key returns the same receipt and posts nothing new' 'POST' "/api/client-invoices/$inv1Id/receipts" $A $rcvBody @(200)
$ig2 = Step 'Admin reads the invoice' 'GET' "/api/client-invoices/$inv1Id" $A $null @(200)
Assert 'It is the same receipt and the invoice still shows 3,00,000 received' (([long]$rcv1again.Json.id -eq $rcv1Id) -and (Near $ig2.Json.receivedAmount 300000))
Check 'Paying 4,08,000.01 when 4,08,000 is owed is refused' 'POST' "/api/client-invoices/$inv1Id/receipts" $A @{ amount = 408000.01; receiptDate = $today; paymentMode = 'Bank' } @(422)
$rcv2 = Step 'Admin records the rest (4,08,000)' 'POST' "/api/client-invoices/$inv1Id/receipts" $A @{ amount = 408000; receiptDate = $today; paymentMode = 'Cash' } @(201)
$rcv2Id = [long]$rcv2.Json.id
$ig = Step 'Admin reads the invoice' 'GET' "/api/client-invoices/$inv1Id" $A $null @(200)
Assert 'The invoice is now fully Received with nothing outstanding' (($ig.Json.status -eq 'Received') -and (Near $ig.Json.outstanding 0) -and (@(AsList $ig.Json.receipts).Count -eq 2))
Check 'A received invoice cannot receive more' 'POST' "/api/client-invoices/$inv1Id/receipts" $A @{ amount = 100; receiptDate = $today; paymentMode = 'Cash' } @(422)

# ---- cancel receipts and the invoice ----
Check 'Cancelling a receipt without a reason is refused' 'POST' "/api/client-receipts/$rcv2Id/cancel" $A @{ reason = '' } @(400)
Check 'Manager cannot cancel a client receipt' 'POST' "/api/client-receipts/$rcv2Id/cancel" $M @{ reason = 'I want to cancel it' } @(403)
$cx2 = Step 'Admin cancels the second receipt' 'POST' "/api/client-receipts/$rcv2Id/cancel" $A @{ reason = 'Client paid by cheque, not cash' } @(200)
Assert 'The receipt is cancelled' ($cx2.Json.status -eq 'Cancelled')
$ig = Step 'Admin reads the invoice' 'GET' "/api/client-invoices/$inv1Id" $A $null @(200)
Assert 'The invoice is partly received again' (($ig.Json.status -eq 'PartiallyReceived') -and (Near $ig.Json.receivedAmount 300000))
Check 'Cancelling it twice is refused' 'POST' "/api/client-receipts/$rcv2Id/cancel" $A @{ reason = 'Trying again' } @(422)
Check 'A posted invoice with receipts cannot be cancelled' 'POST' "/api/client-invoices/$inv1Id/cancel" $A @{ reason = 'Has receipts' } @(422)
$cx1 = Step 'Admin cancels the first receipt' 'POST' "/api/client-receipts/$rcv1Id/cancel" $A @{ reason = 'Cancelling all receipts' } @(200)
$ig = Step 'Admin reads the invoice' 'GET' "/api/client-invoices/$inv1Id" $A $null @(200)
Assert 'The invoice is posted again with nothing received' (($ig.Json.status -eq 'Posted') -and (Near $ig.Json.receivedAmount 0))
Check 'Cancelling without a reason is refused' 'POST' "/api/client-invoices/$inv1Id/cancel" $A @{ reason = '' } @(400)
$civ = Step 'Admin cancels the invoice' 'POST' "/api/client-invoices/$inv1Id/cancel" $A @{ reason = 'Raised by mistake' } @(200)
Assert 'The invoice is cancelled' ($civ.Json.status -eq 'Cancelled')
Check 'A cancelled invoice cannot be posted' 'POST' "/api/client-invoices/$inv1Id/post" $A $null @(422)
Check 'A cancelled invoice cannot receive money' 'POST' "/api/client-invoices/$inv1Id/receipts" $A @{ amount = 100; receiptDate = $today; paymentMode = 'Cash' } @(422)

# ---- discard and budget limit ----
$inv2 = Step 'Admin creates a second invoice (draft)' 'POST' '/api/client-invoices' $A @{ projectId = $projA; invoiceDate = $today; amount = 200000; taxPercent = 18; description = 'Second milestone' } @(201)
$inv2Id = [long]$inv2.Json.id
Check 'Admin discards the draft invoice' 'DELETE' "/api/client-invoices/$inv2Id" $A $null @(204)
Check 'The discarded invoice is gone' 'GET' "/api/client-invoices/$inv2Id" $A $null @(404)

# An invoice that exceeds 1.5x the project budget is refused.
# Project A has a budget set in the check tests: project budget from the API response.
$projRec = Step 'Admin reads the project' 'GET' "/api/projects/$projA" $A $null @(200)
$projBudget = [decimal]$projRec.Json.approvedBudget
$tooMuch = [math]::Round($projBudget * 1.6, 2)
Check "An invoice that exceeds 1.5x the approved project budget is refused ($tooMuch against ${projBudget}x1.5)" 'POST' '/api/client-invoices' $A @{ projectId = $projA; invoiceDate = $today; amount = $tooMuch; taxPercent = 0; description = 'Way too much' } @(422)

# ---- project invoicing summary ----
Check 'Admin reads the project invoicing summary for manager 2 project' 'GET' "/api/projects/$projB/invoicing-summary" $A $null @(200)Assert 'The summary shows the approved budget and what is invoiced' (($sum.Json.approvedBudget -gt 0) -and ($sum.Json.totalInvoiced -ge 0))

# ---- receivables and lists ----
$inv3 = Step 'Admin creates and posts an invoice for 2,00,000 to check the receivables' 'POST' '/api/client-invoices' $A @{ projectId = $projA; invoiceDate = $today; amount = 200000; taxPercent = 18; description = 'Receivables test' } @(201)
$inv3Id = [long]$inv3.Json.id
Check 'Admin posts it' 'POST' "/api/client-invoices/$inv3Id/post" $A $null @(200)
$rcv = Step 'Admin reads the receivables' 'GET' '/api/client-invoices/receivables' $A $null @(200)
Assert 'There is at least one open invoice in receivables' ([int]$rcv.Json.openInvoices -ge 1)
Assert 'The total outstanding is greater than zero' ([decimal]$rcv.Json.totalOutstanding -gt 0)
Check 'Admin lists all invoices' 'GET' '/api/client-invoices?pageSize=100' $A $null @(200)
Check 'Admin lists overdue invoices' 'GET' '/api/client-invoices?overdue=true' $A $null @(200)
Check 'Admin lists client receipts' 'GET' '/api/client-receipts?pageSize=100' $A $null @(200)
Check 'Admin lists posted invoices of project A' 'GET' "/api/client-invoices?projectId=$projA&status=Posted" $A $null @(200)
Check 'A date range that ends before it starts is refused' 'GET' "/api/client-invoices?from=$today&to=$yesterday" $A $null @(400)
Check 'Manager 1 cannot list client invoices: not allowed' 'GET' '/api/client-invoices' $M $null @(403)
Check 'Admin reads the project invoicing summary for manager 2 project again' 'GET' "/api/projects/$projB/invoicing-summary" $A $null @(200)
# ------------------------------------------------------------ 10h. petty cash

Section '10h. Petty cash accounts, funding, expenses, replenishment'

$pcBody = @{ projectId = $projA; name = 'Phoenix Mall Site Cash'; openingBalance = 5000; notes = 'Daily petty cash float' }

# ---- who may do what ----
Check 'Manager cannot create an account' 'POST' '/api/petty-cash/accounts' $M $pcBody @(403)
Check 'Manager cannot fund an account' 'POST' '/api/petty-cash/accounts/1/fund' $M @{ transactionDate = $today; amount = 100; description = 'Test' } @(403)

# ---- create ----
Check 'A negative opening balance is refused' 'POST' '/api/petty-cash/accounts' $A @{ projectId = $projA; name = 'Bad'; openingBalance = -1 } @(400)
Check 'Opening balance with 3 decimals is refused' 'POST' '/api/petty-cash/accounts' $A @{ projectId = $projA; name = 'Bad'; openingBalance = 100.123 } @(400)
Check 'An empty name is refused' 'POST' '/api/petty-cash/accounts' $A @{ projectId = $projA; name = ''; openingBalance = 1000 } @(400)
$pc1 = Step 'Admin creates an account for project A with 5,000 opening balance' 'POST' '/api/petty-cash/accounts' $A $pcBody @(201)
$pc1Id = [long]$pc1.Json.id
Assert 'The account has a generated number and balance of 5,000' (([string]$pc1.Json.accountNumber -like 'PC-*') -and (Near $pc1.Json.currentBalance 5000))

# ---- ledger ----
$led = Step 'Admin reads the ledger' 'GET' "/api/petty-cash/accounts/$pc1Id" $A $null @(200)
Assert 'The ledger has 1 opening transaction' (@(AsList $led.Json.transactions).Count -eq 1)
Assert 'The opening transaction shows balance 5,000' (Near (@(AsList $led.Json.transactions)[0].balanceAfter) 5000)

# ---- funding ----
Check 'A funding amount of zero is refused' 'POST' "/api/petty-cash/accounts/$pc1Id/fund" $A @{ transactionDate = $today; amount = 0; description = 'Zero' } @(400)
Check 'A future funding date is refused' 'POST' "/api/petty-cash/accounts/$pc1Id/fund" $A @{ transactionDate = $tomorrow; amount = 500; description = 'Future' } @(400)
$fund = Step 'Admin tops up the float by 2,000' 'POST' "/api/petty-cash/accounts/$pc1Id/fund" $A @{ transactionDate = $today; amount = 2000; description = 'Monthly top-up'; referenceNumber = 'CHQ-001' } @(200)
Assert 'Balance after funding is 7,000' (Near $fund.Json.balanceAfter 7000)
$led = Step 'Admin reads the ledger' 'GET' "/api/petty-cash/accounts/$pc1Id" $A $null @(200)
Assert 'Current balance is 7,000' (Near $led.Json.account.currentBalance 7000)

# ---- expenses ----
Check 'An expense more than the balance is refused' 'POST' "/api/petty-cash/accounts/$pc1Id/expense" $M @{ transactionDate = $today; amount = 8000; description = 'Too much' } @(422)
Check 'An expense with no description is refused' 'POST' "/api/petty-cash/accounts/$pc1Id/expense" $M @{ transactionDate = $today; amount = 100; description = '' } @(400)
$exp1 = Step 'Manager records an expense of 1,500' 'POST' "/api/petty-cash/accounts/$pc1Id/expense" $M @{ transactionDate = $today; amount = 1500; description = 'Tea and refreshments'; voucherNumber = 'V-001' } @(200)
Assert 'Expense has a generated PCE number and balance is 5,500' (([string]$exp1.Json.txNumber -like 'PCE-*') -and (Near $exp1.Json.balanceAfter 5500))
$exp2 = Step 'Manager records another expense of 500' 'POST' "/api/petty-cash/accounts/$pc1Id/expense" $M @{ transactionDate = $today; amount = 500; description = 'Transport to site' } @(200)
Assert 'Balance after second expense is 5,000' (Near $exp2.Json.balanceAfter 5000)

# ---- replenishment ----
$replBody = @{ transactionDate = $today; amount = 2000; description = 'Request reimbursement for week expenses' }
$repl = Step 'Manager requests replenishment of 2,000' 'POST' "/api/petty-cash/accounts/$pc1Id/replenish" $M $replBody @(200)
$replId = [long]$repl.Json.id
Assert 'Replenishment is in Requested state and balance is unchanged (still 5,000)' (($repl.Json.replenishStatus -eq 'Requested') -and (Near $repl.Json.balanceAfter 5000))
Check 'A second replenishment request while one is pending is refused' 'POST' "/api/petty-cash/accounts/$pc1Id/replenish" $M $replBody @(422)
Check 'Manager cannot decide a replenishment' 'POST' "/api/petty-cash/transactions/$replId/decide" $M @{ approve = $true } @(403)
$dec = Step 'Admin approves the replenishment' 'POST' "/api/petty-cash/transactions/$replId/decide" $A @{ approve = $true; note = 'Approved, cash issued' } @(200)
Assert 'The replenishment is Approved and balance is now 7,000' (($dec.Json.replenishStatus -eq 'Approved') -and (Near $dec.Json.balanceAfter 7000))
$led = Step 'Admin reads the final ledger' 'GET' "/api/petty-cash/accounts/$pc1Id" $A $null @(200)
Assert 'The ledger has 5 transactions (opening, funding, 2 expenses, replenishment)' (@(AsList $led.Json.transactions).Count -eq 5)
Assert 'TotalSpent is 2,000' (Near $led.Json.totalSpent 2000)
Assert 'TotalReplenished is 2,000' (Near $led.Json.totalReplenished 2000)
Assert 'TotalFunded is 2,000' (Near $led.Json.totalFunded 2000)

# ---- reject a replenishment ----
$repl2 = Step 'Manager requests another replenishment' 'POST' "/api/petty-cash/accounts/$pc1Id/replenish" $M @{ transactionDate = $today; amount = 3000; description = 'Another week expenses' } @(200)
$repl2Id = [long]$repl2.Json.id
Check 'Admin rejects without a reason is refused' 'POST' "/api/petty-cash/transactions/$repl2Id/decide" $A @{ approve = $false; note = '' } @(400)
$rej = Step 'Admin rejects the replenishment' 'POST' "/api/petty-cash/transactions/$repl2Id/decide" $A @{ approve = $false; note = 'Receipts missing, resubmit with vouchers' } @(200)
Assert 'The replenishment is Rejected and balance is unchanged' (($rej.Json.replenishStatus -eq 'Rejected') -and (Near $rej.Json.balanceAfter 7000))
Check 'Deciding the same replenishment twice is refused' 'POST' "/api/petty-cash/transactions/$repl2Id/decide" $A @{ approve = $true } @(422)

# ---- project scope ----
Check 'Manager 2 cannot see project A accounts' 'GET' "/api/petty-cash/accounts/$pc1Id" $M2 $null @(404)
Check 'Manager 2 cannot expense from project A account' 'POST' "/api/petty-cash/accounts/$pc1Id/expense" $M2 @{ transactionDate = $today; amount = 100; description = 'Wrong project' } @(404)

# ---- lists ----
Check 'Admin lists all accounts' 'GET' '/api/petty-cash/accounts?pageSize=100' $A $null @(200)
Check 'Manager lists accounts for their project' 'GET' "/api/petty-cash/accounts?projectId=$projA" $M $null @(200)

# ------------------------------------------------------------ 11. run last

Section '11. Final changes (these end things for good)'
Check 'Admin ends worker 1''s project assignment today' 'POST' "/api/workers/$w1Id/assignments/$assignId/end" $A @{ toDate = $today } @(204)
Check 'Manager marks worker 2 as left' 'POST' "/api/workers/$w2Id/status" $M @{ status = 'Left'; leavingDate = $today } @(200)
Check 'A worker who left cannot be edited' 'PUT' "/api/workers/$w2Id" $M @{ fullName = 'x'; tradeId = $tradeId; wageType = 'Daily'; wageRate = 1; joiningDate = $lastWeek; rowVersion = 'AAAAAAAAB9g=' } @(422)

# ------------------------------------------------------------ result

Write-Host ''
Write-Host '======================================================' -ForegroundColor Cyan
if ($script:Fail -eq 0) {
    Write-Host ("  ALL {0} CHECKS PASSED" -f $script:Pass) -ForegroundColor Green
    exit 0
}
Write-Host ("  {0} passed, {1} FAILED" -f $script:Pass, $script:Fail) -ForegroundColor Red
Write-Host ''
Write-Host 'Failed checks:' -ForegroundColor Red
foreach ($f in $script:Failures) { Write-Host "  - $f" -ForegroundColor Red }
exit 1

