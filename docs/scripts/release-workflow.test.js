const assert = require('node:assert/strict');
const fs = require('node:fs');
const path = require('node:path');
const test = require('node:test');
const {spawnSync} = require('node:child_process');

const repositoryRoot = path.resolve(__dirname, '..', '..');
const workflowsRoot = path.resolve(
  repositoryRoot,
  '.github',
  'workflows',
);
const releaseWorkflow = fs.readFileSync(
  path.join(workflowsRoot, 'release.yml'),
  'utf8',
);
const docsWorkflow = fs.readFileSync(
  path.join(workflowsRoot, 'publish-docs.yml'),
  'utf8',
);
const ciWorkflow = fs.readFileSync(
  path.join(workflowsRoot, 'ci.yml'),
  'utf8',
);
const releaseSolutionFilter = JSON.parse(
  fs.readFileSync(path.join(repositoryRoot, 'StaticNorth.Valiant.Release.slnf'), 'utf8'),
);
const solution = fs.readFileSync(
  path.join(repositoryRoot, 'StaticNorth.Valiant.sln'),
  'utf8',
);

function job(workflow, name) {
  const marker = `\n  ${name}:\n`;
  const start = workflow.indexOf(marker);
  assert.notEqual(start, -1, `Missing ${name} job.`);
  const remainder = workflow.slice(start + marker.length);
  const next = remainder.search(/\n  [a-z0-9-]+:\n/);
  const end = next === -1 ? workflow.length : start + marker.length + next;
  return workflow.slice(start, end);
}

function jobNames(workflow) {
  const jobs = workflow.slice(workflow.indexOf('\njobs:\n') + '\njobs:\n'.length);
  return [...jobs.matchAll(/^  ([a-z0-9-]+):$/gm)].map((match) => match[1]);
}

test('CI validates pushes and pull requests on main', () => {
  assert.match(
    ciWorkflow,
    /^on:\n  push:\n    branches:\n      - main\n  pull_request:\n    branches:\n      - main$/m,
  );
  assert.doesNotMatch(ciWorkflow, /branches:\n\s+- develop/);
});

test('CI and release locked restores gate transitive NuGet advisories', () => {
  assert.match(
    job(ciWorkflow, 'dependency-audit'),
    /dotnet restore StaticNorth\.Valiant\.sln --locked-mode -p:NuGetAuditMode=all/,
  );
  assert.match(
    job(releaseWorkflow, 'prepare'),
    /dotnet restore StaticNorth\.Valiant\.Release\.slnf --locked-mode -p:NuGetAuditMode=all/,
  );
});

test('published releases only verify and publish NuGet packages', () => {
  assert.match(
    releaseWorkflow,
    /^on:\n  release:\n    types:\n      - published$/m,
  );
  assert.deepEqual(jobNames(releaseWorkflow), ['prepare', 'publish-nuget']);
  assert.match(job(releaseWorkflow, 'publish-nuget'), /needs: prepare/);
  assert.match(job(releaseWorkflow, 'publish-nuget'), /id-token: write/);
  assert.doesNotMatch(
    releaseWorkflow,
    /docs_major|docs:snapshot|docs:import|DOCS_INCLUDE_CURRENT|CLOUDFLARE_|wrangler|setup-node/,
  );
});

test('release uploads and publishes manifest entries and rejects duplicate versions', () => {
  const prepare = job(releaseWorkflow, 'prepare');
  const publish = job(releaseWorkflow, 'publish-nuget');
  assert.match(prepare, /mktemp -d .*valiant-/);
  assert.match(prepare, /path: \$\{\{ steps\.verified\.outputs\.paths \}\}/);
  assert.match(prepare, /< "\$output\/verified-packages\.sha256"/);
  assert.match(publish, /sha256sum --strict --check verified-packages\.sha256/);
  assert.match(publish, /done < verified-packages\.sha256/);
  assert.match(publish, /"\$status" != 404/);
  assert.doesNotMatch(publish, /--skip-duplicate/);
});

test('release version accepts SemVer prereleases with repeated or edge hyphens', {skip: process.platform === 'win32'}, () => {
  const script = path.join(repositoryRoot, '.github', 'scripts', 'derive-release-version.sh');
  for (const tag of ['v1.4.0-rc--hotfix', '1.4.0--alpha.beta-', '1.4.0-0']) {
    const result = spawnSync('bash', [script, tag], {encoding: 'utf8'});
    assert.equal(result.status, 0, result.stderr);
    assert.ok(result.stdout.includes(`package_version=${tag.replace(/^v/, '')}\n`));
  }
  for (const tag of ['1.4.0-01', '1.4.0-rc..hotfix', '1.4.0+build']) {
    assert.equal(spawnSync('bash', [script, tag]).status, 1, tag);
  }
});

test('release verification excludes the documentation project', () => {
  assert.match(
    releaseWorkflow,
    /dotnet restore StaticNorth\.Valiant\.Release\.slnf --locked-mode/,
  );
  assert.match(releaseWorkflow, /dotnet build StaticNorth\.Valiant\.Release\.slnf/);
  assert.match(
    releaseWorkflow,
    /dotnet test --solution StaticNorth\.Valiant\.Release\.slnf/,
  );
  assert.match(
    releaseWorkflow,
    /dotnet sln StaticNorth\.Valiant\.Release\.slnf list/,
  );
  assert.doesNotMatch(
    releaseWorkflow,
    /dotnet (?:restore|build|test|sln) StaticNorth\.Valiant\.sln/,
  );
  assert.doesNotMatch(releaseWorkflow, /StaticNorth\.Valiant\.sln(?!f)/);

  const solutionProjects = [...solution.matchAll(
    /^Project\([^)]*\) = .*?, "([^"]+\.csproj)"/gm,
  )]
    .map((match) => match[1].replaceAll('\\', '/'))
    .sort();
  const filteredProjects = [...releaseSolutionFilter.solution.projects].sort();

  assert.equal(releaseSolutionFilter.solution.path, 'StaticNorth.Valiant.sln');
  assert.deepEqual(filteredProjects, solutionProjects);
  assert.doesNotMatch(JSON.stringify(releaseSolutionFilter), /\.esproj/);
  assert.doesNotMatch(JSON.stringify(releaseSolutionFilter), /docs\//);
});

test('documentation publication is a separate manual workflow', () => {
  assert.match(
    docsWorkflow,
    /^on:\n  workflow_dispatch:\n\npermissions:\n  contents: read$/m,
  );
  assert.doesNotMatch(docsWorkflow, /^  (push|release):/m);
  assert.deepEqual(jobNames(docsWorkflow), [
    'prepare',
    'generate-docs-snapshot',
    'verify-docs-candidate',
    'propose-docs-snapshot',
    'verify-docs',
    'deploy-docs',
  ]);
});

test('NuGet and docs publication use separate production environments', () => {
  assert.match(job(releaseWorkflow, 'publish-nuget'), /^    environment: production$/m);
  assert.match(job(docsWorkflow, 'deploy-docs'), /^    environment: docs-production$/m);
});

test('documentation workflows run the dependency audit gate with bounded builds', () => {
  const ciDocsJob = job(ciWorkflow, 'build-docs');
  assert.match(ciDocsJob, /timeout-minutes: 20/);
  assert.match(ciDocsJob, /npm run audit:dependencies/);
  assert.doesNotMatch(ciDocsJob, /npm audit/);

  for (const name of ['generate-docs-snapshot', 'verify-docs']) {
    assert.match(job(docsWorkflow, name), /npm run audit:dependencies/);
    assert.doesNotMatch(job(docsWorkflow, name), /npm audit/);
  }

  for (const name of ['verify-docs-candidate', 'verify-docs']) {
    assert.match(job(docsWorkflow, name), /timeout-minutes: 20/);
  }
});

test('documentation publication pins the tracked major and main source SHA', () => {
  const prepare = job(docsWorkflow, 'prepare');
  assert.match(prepare, /if: github\.ref == 'refs\/heads\/main'/);
  assert.match(prepare, /node docs\/scripts\/current-major\.js/);
  assert.doesNotMatch(docsWorkflow, /inputs\.major|github\.event\.inputs/);

  const sourceReference = /ref: \$\{\{ github\.sha \}\}/;
  assert.match(prepare, sourceReference);
  assert.match(job(docsWorkflow, 'generate-docs-snapshot'), sourceReference);
  assert.match(job(docsWorkflow, 'verify-docs-candidate'), sourceReference);
  assert.match(job(docsWorkflow, 'propose-docs-snapshot'), sourceReference);
});

test('documentation publication keeps credentials and permissions narrowly scoped', () => {
  assert.doesNotMatch(docsWorkflow, /^\s+(cache|cache-dependency-path):/m);
  assert.equal(
    docsWorkflow.match(/package-manager-cache: false/g)?.length,
    docsWorkflow.match(/uses: actions\/setup-node@/g)?.length,
  );
  assert.equal(docsWorkflow.match(/contents: write/g)?.length, 1);
  assert.match(job(docsWorkflow, 'propose-docs-snapshot'), /contents: write/);
  assert.equal(docsWorkflow.match(/deployments: write/g)?.length, 1);
  assert.match(job(docsWorkflow, 'deploy-docs'), /deployments: write/);

  for (const name of [
    'prepare',
    'generate-docs-snapshot',
    'verify-docs-candidate',
    'propose-docs-snapshot',
    'verify-docs',
  ]) {
    assert.doesNotMatch(
      job(docsWorkflow, name),
      /secrets\.CLOUDFLARE_(ACCOUNT_ID|API_TOKEN)/,
    );
  }

  const deploy = job(docsWorkflow, 'deploy-docs');
  assert.match(deploy, /secrets\.CLOUDFLARE_ACCOUNT_ID/);
  assert.match(deploy, /secrets\.CLOUDFLARE_API_TOKEN/);
});

test('changed documentation snapshots require a pull request before deployment', () => {
  const propose = job(docsWorkflow, 'propose-docs-snapshot');
  assert.match(propose, /remote_head="\$\(git rev-parse origin\/main\)"/);
  assert.match(propose, /\[ "\$remote_head" != "\$DOCS_SOURCE_SHA" \]/);
  assert.match(propose, /snapshot_branch="docs\/snapshot-v\$DOCS_MAJOR-\$DOCS_SOURCE_SHA"/);
  assert.match(propose, /git push origin "HEAD:\$snapshot_ref"/);
  assert.match(propose, /Open the documentation snapshot pull request/);
  assert.match(propose, /snapshot_pending=true/);
  assert.match(propose, /snapshot_pending=false/);
  assert.match(
    propose,
    /git add \\\n\s+docs\/versions\.json \\\n\s+docs\/versioned_docs \\\n\s+docs\/versioned_sidebars/,
  );
  assert.match(
    job(docsWorkflow, 'verify-docs'),
    /if: needs\.propose-docs-snapshot\.outputs\.snapshot_pending == 'false'/,
  );
  assert.match(job(docsWorkflow, 'deploy-docs'), /needs:\n      - prepare\n      - verify-docs/);
  assert.doesNotMatch(docsWorkflow, /HEAD:(?:main|develop)|pull-requests: write/);
});

test('the final docs artifact is built and deployed from the reviewed SHA', () => {
  const reviewedReference =
    /ref: \$\{\{ github\.sha \}\}/;
  const verify = job(docsWorkflow, 'verify-docs');
  const deploy = job(docsWorkflow, 'deploy-docs');

  assert.match(verify, reviewedReference);
  assert.match(verify, /npm run build/);
  assert.match(verify, /Upload verified documentation site/);
  assert.match(deploy, reviewedReference);
  assert.match(deploy, /Download verified documentation site/);
  assert.match(deploy, /DOCS_DEPLOYMENT_URL: \$\{\{ steps\.deploy\.outputs\.deployment-url \}\}/);
  assert.match(deploy, /DOCS_EXPECTED_REVISION: \$\{\{ github\.sha \}\}/);
  assert.match(deploy, /node docs\/scripts\/check-agent-http\.mjs "\$\{DOCS_DEPLOYMENT_URL:\?Wrangler did not return a deployment URL\}"/);
  assert.doesNotMatch(deploy, /check-agent-http\.mjs https:\/\/valiant\.staticnorth\.dev/);
  assert.doesNotMatch(deploy, /npm run build/);
});

test('docs deploy verifies locked Wrangler before giving Cloudflare credentials to the action', () => {
  const deploy = job(docsWorkflow, 'deploy-docs');
  const install = deploy.indexOf('Install and verify locked Wrangler');
  const credentials = deploy.indexOf('secrets.CLOUDFLARE_API_TOKEN');
  assert.ok(install >= 0 && credentials > install);
  assert.match(deploy.slice(install, credentials), /npm ci --no-audit/);
  assert.match(deploy.slice(install, credentials), /node_modules\/\.bin\/wrangler --version/);
  assert.match(deploy, /npm_config_dry_run: "true"/);
  assert.match(deploy, /npm_config_offline: "true"/);
  assert.match(deploy, /npm_config_ignore_scripts: "true"/);
  assert.match(deploy, new RegExp(`wranglerVersion: ${require('../package.json').dependencies.wrangler.replaceAll('.', '\\.')}\\s`));
});

test('manual publication idempotently provisions the shared Cloudflare project', () => {
  const deploy = job(docsWorkflow, 'deploy-docs');

  assert.match(docsWorkflow, /CLOUDFLARE_PAGES_PROJECT: valiant-docs/);
  assert.match(docsWorkflow, /CLOUDFLARE_PAGES_PRODUCTION_BRANCH: main/);
  assert.match(deploy, /git ls-remote --exit-code origin refs\/heads\/main/);
  assert.match(
    deploy,
    /bash \.github\/scripts\/ensure-cloudflare-pages-project\.sh/,
  );
  assert.match(
    deploy,
    /--project-name=\$\{\{ env\.CLOUDFLARE_PAGES_PROJECT \}\}/,
  );
  assert.match(
    deploy,
    /--branch=\$\{\{ env\.CLOUDFLARE_PAGES_PRODUCTION_BRANCH \}\}/,
  );
});

test('manual publication uses one shared documentation version artifact', () => {
  assert.doesNotMatch(
    docsWorkflow,
    /(endpoints|mapping|settings)_(versions|versioned_docs|versioned_sidebars)/,
  );
  assert.match(
    job(docsWorkflow, 'generate-docs-snapshot'),
    /versioned_docs\/version-\$DOCS_MAJOR/,
  );
  assert.match(
    job(docsWorkflow, 'generate-docs-snapshot'),
    /versioned_sidebars\/version-\$DOCS_MAJOR-sidebars\.json/,
  );
  assert.match(job(docsWorkflow, 'propose-docs-snapshot'), /docs\/versions\.json/);
  assert.match(docsWorkflow, /route="docs\/build\/\$major\/\$product\/index\.html"/);
  assert.doesNotMatch(docsWorkflow, /docs\/build\/\$product\/\$major\/index\.html/);
});
