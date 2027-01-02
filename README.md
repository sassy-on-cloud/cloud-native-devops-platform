# Cloud-Native DevOps Platform

A hands-on cloud-native platform built to demonstrate how a containerized application can be developed, provisioned, secured, and deployed using modern DevOps practices.

The project is being developed incrementally, with each stage solving a practical deployment or infrastructure problem rather than simply adding technologies.

---

## Project Goal

The goal is to build a repeatable deployment platform where application code can move from a developer commit to a running AWS workload through an automated and secure delivery pipeline.

The project focuses on:

- Infrastructure as Code
- Containerization
- Automated CI/CD
- Secure AWS authentication
- Container orchestration
- Application availability
- Monitoring and observability
- Cloud security

---

## Current Architecture

```text
Developer
    |
    | git push
    v
GitHub Repository
    |
    v
GitHub Actions
    |
    | OIDC
    v
AWS IAM Role
    |
    +-------------------+
    |                   |
    v                   v
Docker Build        Amazon ECR
    |                   |
    +--------->---------+
              |
              v
       Amazon ECS Fargate
              |
              v
   Application Load Balancer
              |
              v
      CloudOps Provisioner
```
## Application

The current application is CloudOps Provisioner, an ASP.NET Core MVC application that provides a simple interface for submitting infrastructure provisioning requests.
Current Functionality
- Provisioning request form
- Environment selection
- AWS region selection
- Deployment platform selection
- Request history
- Platform status information
- PostgreSQL-backed persistent request storage
- Entity Framework Core database migrations
- Server-side input validation and anti-forgery protection
- Provisioning request status tracking
- Automated unit and HTTP integration tests
- Automated model-validation and HTTP integration tests

## Application Stack
- ASP.NET Core MVC
- .NET 10
- C#
- Docker

## AWS Infrastructure
The AWS infrastructure is provisioned using Terraform.

## Current Resources
- Custom VPC: 10.20.0.0/16
- Two public subnets across two Availability Zones
- Internet Gateway
- Public route table
- Amazon ECR repository
- Application Load Balancer
- ALB security group
- ECS security group
- ECS Fargate cluster
- ECS Fargate service
- ECS task definition
- CloudWatch log group

The current Fargate deployment uses public subnets with public IP assignment to avoid introducing a NAT Gateway and its additional cost during the learning project.

## Infrastructure as Code

Terraform manages the AWS infrastructure so that the environment can be reproduced consistently rather than created manually through the AWS Console.

Terraform is currently responsible for:

- Networking
- Amazon ECR
- Load balancing
- Amazon ECS
- Security groups
- CloudWatch logging
- Resource naming and tagging

### Optional RDS PostgreSQL Preparation

Terraform now includes optional private RDS PostgreSQL resources. They are
disabled by default with `enable_database = false`, so the existing VPC,
public subnets, ECS service, task definition, and security groups are unchanged
unless the option is explicitly enabled. See
[`terraform/terraform.tfvars.example`](./terraform/terraform.tfvars.example)
for the non-secret configuration values.

When enabled, Terraform creates two database subnets in the same separate
Availability Zones as the existing public subnets, one database route table and
two subnet associations, a database subnet group, an RDS security group and
its ECS-only ingress rule, and a single RDS PostgreSQL instance. These optional
resources all have zero instances while the feature is disabled. The database
is not publicly accessible. Its security group permits TCP 5432 only from the
existing ECS task security group. The Fargate service remains in its existing
public subnets with its current public-IP configuration; communication with
the private database uses the VPC's local route. No NAT Gateway is needed for
ECS-to-RDS traffic, and no NAT Gateway is added.

Set `enable_database = true` in a local Terraform variables file to include
these resources in a reviewed Terraform plan. To disable the database,
`enable_database` must be set to `false`; this removes the optional database
resources, not merely their network access. The RDS instance defaults to
single-AZ, encrypted `gp3` storage, seven-day automated backups, and deletion
protection. Instance class, initial and maximum storage, backup retention,
Multi-AZ deployment, and deletion protection are configurable. Before
intentionally removing an enabled database, preserve its data and final
snapshot; because deletion protection defaults to enabled, disable protection
in a separately reviewed change first. Use a unique
`database_final_snapshot_identifier` for each final snapshot.

RDS manages the master password and creates its master secret in AWS Secrets
Manager. Terraform exposes only the secret ARN alongside the private endpoint,
database name, and port; it does not output the password or configure ECS
secret injection. ECS-to-RDS connectivity is scoped by security-group
reference, not a public CIDR. Application secret injection is a later milestone.
The default engine version is the PostgreSQL 16 major version, allowing RDS to
choose a currently available minor in the selected region; a major.minor value
can be supplied when deliberately pinning a minor version.

Database costs depend on instance class and running time, single-AZ versus
Multi-AZ deployment, allocated and autoscaled storage, automated backups and
final snapshots, and the Secrets Manager secret. This configuration does not
include a cost estimate; check current AWS pricing for the selected region and
options. VPC subnets, route tables, and security groups avoid NAT Gateway
charges because no NAT Gateway is required for this path.

This is Terraform preparation only: no AWS resources have been created or
modified as part of this milestone.

### Optional ALB HTTPS

The existing HTTP listener and target group remain in place. To prepare HTTPS,
set `acm_certificate_arn` in a local Terraform variables file to the ARN of an
already-issued and validated ACM certificate in the same AWS region as the
ALB. Terraform does not create certificates or assume a domain name. The
certificate must cover the hostname clients will use, and DNS for that
hostname must point to the ALB.

With an ARN configured, Terraform conditionally creates an HTTPS listener on
port 443 using `ELBSecurityPolicy-TLS13-1-2-2021-06` and forwards to the
existing application target group. The port 80 listener redirects to HTTPS
with HTTP 301 responses. Without an ARN, the HTTPS listener is absent and
existing HTTP requests continue to forward to the application. The ALB
security group allows public ports 80 and 443; ECS application ingress remains
limited to port 8080 from the ALB security group. Existing target-group health
checks remain unchanged.

The app processes one `X-Forwarded-For`/`X-Forwarded-Proto` hop only when the
request came from a configured trusted proxy network. By default, the trusted
networks are the existing ALB public subnet CIDRs `10.20.1.0/24` and
`10.20.2.0/24`. If either ALB subnet CIDR changes, set the comma-separated
`ForwardedHeaders__KnownNetworks` application setting to the exact trusted
ALB subnet CIDRs (for example, `10.21.1.0/24,10.21.2.0/24`). Every entry is
validated at startup; empty or invalid CIDRs stop startup. Do not configure
the whole VPC or untrusted client networks. Forwarded headers are processed
before HSTS or HTTPS redirection.
ASP.NET Core's HTTPS redirection is opt-in with `Https__Enabled=true`, avoiding
an HTTP redirect loop for the current HTTP-only deployment; the ALB handles
client HTTP redirects when its certificate listener is enabled. HSTS is
production-only and is emitted only for requests the app recognizes as HTTPS.
Local HTTP development remains unchanged.

ASP.NET Core antiforgery cookies are HttpOnly and SameSite Strict; they are
marked Secure when the request is HTTPS, including HTTPS terminated at the ALB
after trusted forwarded headers are processed. This preserves HTTP-only
behavior when HTTPS is not enabled. The application has no authentication
scheme or authentication cookies, and this change does not introduce login
requirements.

The application container now runs as the non-root user provided by the .NET
runtime image, and its ECS definition explicitly disables privileged mode.
The existing 256 CPU/512 MiB sizing, public task IPs, ECS execution-role ARN,
and security-group egress are unchanged to avoid deployment or networking
breakage. Tasks still have public IPs, although the ECS security group accepts
application ingress only from the ALB; removing public IPs requires a separate
egress design and could add NAT or endpoint costs. No ECS task role is
configured. A dedicated task role, scoped execution-role permissions,
read-only root filesystem with tested writable paths, reduced egress, and
resource-sizing changes require IAM review and/or runtime validation before
migration.

The deployment workflow grants `id-token: write` only to its deployment job
and uses the existing OIDC-assumed role; the CI workflow retains
`contents: read` only. No static AWS credentials are present. The role ARN is
currently configured in the workflow, and its exact AWS policy must continue
to be reviewed and restricted to the required ECR/ECS operations.

ACM public certificates have no additional certificate charge. The ALB and
its hourly and load-balancer-capacity usage continue to incur AWS costs;
enabling HTTPS itself does not remove those ALB charges. Existing public IPv4
address charges may also apply to internet-facing networking. No WAF, NAT
Gateway, or other paid service was added.

### Optional CloudWatch Monitoring

The CloudWatch dashboard and infrastructure alarms are controlled by
`enable_monitoring`, which defaults to `false`. Set it to `true` in a reviewed
Terraform variable configuration to include the monitoring resources. With
the default disabled value, Terraform creates no monitoring dashboard or
metric alarms, and the existing ECS, ALB, and log-group behavior is unchanged.

The dashboard uses Terraform-derived ECS cluster/service and ALB/target-group
dimensions. It shows ECS CPU and memory utilization (five-minute averages),
ALB healthy and unhealthy target counts, target response-time p95, target and
load-balancer 5xx response counts, and request count. ALB count widgets use
five-minute sums; target response time uses the p95 statistic. These are
standard ECS and ALB metrics; Container Insights is not enabled.

Default alarm behavior when monitoring is enabled:

| Alarm | Default condition |
|---|---|
| ECS CPU | Average utilization at least 80% for 3 of 5 one-minute periods |
| ECS memory | Average utilization at least 80% for 3 of 5 one-minute periods |
| ALB unhealthy targets | Maximum unhealthy target count at least 1 for 2 consecutive one-minute periods |
| ALB zero healthy targets | Minimum healthy target count below 1 for 2 consecutive one-minute periods |
| Target-generated 5xx | At least 5 target 5xx responses in each of 2 consecutive five-minute periods |
| Load-balancer-generated 5xx | At least 3 load-balancer 5xx responses in each of 2 consecutive five-minute periods |

Thresholds, utilization/health periods, and evaluation periods/datapoints are
configurable through `ecs_cpu_alarm_threshold`,
`ecs_memory_alarm_threshold`, `ecs_utilization_alarm_*`,
`alb_health_alarm_*`, `alb_target_5xx_alarm_threshold`,
`alb_load_balancer_5xx_alarm_threshold`, and `alb_5xx_alarm_*` variables.
Metric alarms use `treat_missing_data = "notBreaching"` so sparse or missing
ALB traffic metrics do not notify as errors during idle periods. Consequently,
missing target-health samples alone do not prove an outage; the zero-healthy
alarm triggers when CloudWatch reports a healthy-host value below one for its
configured periods.

Alarms are created even when no notification action is configured. To connect
notifications, set `monitoring_alarm_action_arns` to one or more already
existing CloudWatch alarm action ARNs, such as a topic ARN your organization
has provisioned. The default is an empty list; Terraform does not create an
SNS topic, subscription, or notification destination.

CloudWatch dashboards and metric alarms can incur charges depending on account
allowances, region, and usage. ECS standard service metrics are vended
metrics; this configuration adds no Container Insights, custom metrics, log
metric filters, access-log storage, or third-party monitoring. Existing
CloudWatch application log retention remains seven days. The ALB's existing
hourly, LCU, and public IPv4 charges are unchanged.

To disable monitoring, set `enable_monitoring = false`. Terraform then plans
removal of the optional dashboard and alarms, while leaving the application,
ECS/ALB networking, and existing log group unchanged. Outputs
`monitoring_dashboard_name` and `monitoring_dashboard_url` are null when
monitoring is disabled.

These are configuration changes only. No AWS resources are created until a
reviewed Terraform apply is performed.

## CI/CD Pipeline

The project includes an automated GitHub Actions deployment pipeline.

A push to the main branch triggers the deployment workflow.

## Pipeline Flow

```text
Git Push
   |
   v
GitHub Actions
   |
   v
OIDC Authentication
   |
   v
AWS IAM Role
   |
   v
Docker Image Build
   |
   v
Amazon ECR
   |
   | Image tagged with Git commit SHA
   v
ECS Task Definition Revision
   |
   v
ECS Fargate Service
   |
   v
ALB Health Check
   |
   v
Running Application
```

## Secure AWS Authentication

The workflow does not store long-lived AWS access keys in GitHub.

Instead, GitHub Actions uses OpenID Connect (OIDC) to assume a dedicated AWS IAM role.

The IAM trust relationship is restricted to:

- This GitHub repository
- The main branch
- GitHub's OIDC provider
The deployment role follows a least-privilege approach, granting only the AWS permissions required by the deployment pipeline.

## CI/CD Deployment Process
The deployment pipeline performs the following steps:
1. Checks out the application source code.
2. Authenticates to AWS using GitHub Actions OIDC.
3. Logs in to Amazon ECR.
4. Builds the Docker image.
5. Tags the image using the Git commit SHA.
6. Pushes the image to Amazon ECR.
7. Retrieves the current ECS task definition.
8. Updates the task definition with the new container image.
9. Registers a new ECS task definition revision.
10. Deploys the revision to the ECS Fargate service.
11. Waits for ECS service stability.
12. Verifies that the application is healthy behind the Application Load Balancer.

### Deployment Safety Checklist

Before and after a deployment, verify the following:

- [ ] Automated tests pass before AWS authentication, image publishing, and deployment.
- [ ] The Docker image is tagged with the intended Git commit SHA.
- [ ] The ECS task definition references the intended image and has the expected configuration.
- [ ] The ECS service reaches a stable state with the expected number of running tasks.
- [ ] The Application Load Balancer target reports healthy, and the public application responds successfully.
- [ ] Database-dependent changes are not deployed until production database configuration and secrets are ready.
- [ ] If deployment fails, restore the last known-good task definition revision and verify service and target health.

Record the deployed image tag, task definition revision, test result, and health-check result when reviewing a release.

## Deployment Verification
The first automated deployment successfully completed through GitHub Actions.

## Verified Results
- GitHub Actions deployment: successful
- AWS OIDC authentication: successful
- Docker image pushed to ECR: successful
- ECS task definition revision: 2
- Desired ECS tasks: 1
- Running ECS tasks: 1
- Pending ECS tasks: 0
- ALB target health: healthy
- Public application response: HTTP 200
This demonstrates an end-to-end automated deployment from a Git commit to a healthy ECS workload.

## CI/CD Troubleshooting
During implementation, the deployment pipeline encountered and resolved several real-world AWS and GitHub Actions integration issues.

## OIDC Trust Policy
The initial GitHub Actions authentication failed because the repository used GitHub's immutable OIDC subject format for newer repositories.

The IAM trust policy was updated to use the repository and immutable repository/owner identifiers, after which OIDC authentication succeeded.

## ECR Permissions
The pipeline initially lacked permission to describe the ECR repository.

The deployment role was updated with the required ecr:DescribeRepositories permission.

## ECS Permissions
The pipeline also encountered an ECS permission issue when retrieving the task definition.

The IAM policy was refined by separating ECS read permissions from the service update permission.

These troubleshooting steps demonstrated practical IAM debugging and least-privilege policy design rather than relying on broad administrator permissions.

## Security
Security is being incorporated throughout the project rather than added only at the end.

## Current Security Practices
- GitHub Actions OIDC authentication
- No long-lived AWS credentials stored in GitHub
- Dedicated IAM role for CI/CD
- Least-privilege deployment permissions
- Separate ALB and ECS security groups
- ECS application traffic restricted to the ALB security group
- ECR image scanning on push
- Sensitive files excluded through .gitignore
Future security improvements will include AWS WAF and additional application-level security controls.

## Evidence

Project screenshots document application behavior, AWS infrastructure, CI/CD deployments, validation tests, and security verification.

## Application and Docker
- [Application running](./screenshots/02-application-running.png)
- [CloudOps dashboard](./screenshots/03-cloudops-dashboard.png)
- [Provisioning request](./screenshots/04-provisioning-request.png)
- [Unit tests passing](./screenshots/06-unit-tests-passing.png)
- [Docker image built](./screenshots/07-docker-image-built.png)
- [Containerized application](./screenshots/08-containerized-app.png)

## Terraform and AWS Infrastructure
- [Terraform VPC](./screenshots/09-terraform-vpc-created.png)
- [Terraform ECR](./screenshots/10-terraform-ecr-created.png)
- [Two-AZ network](./screenshots/11-terraform-two-az-network.png)
- [ALB security group](./screenshots/12-alb-security-group.png)
- [Terraform target group](./screenshots/13-terraform-target-group.png)
- [Application Load Balancer](./screenshots/14-terraform-application-load-balancer.png)
- [ALB HTTP listener](./screenshots/15-terraform-alb-http-listener.png)
- [ECS cluster](./screenshots/16-terraform-ecs-cluster.png)
- [ECS security group](./screenshots/17-ecs-security-group.png)
- [ECS Fargate application](./screenshots/18-ecs-fargate-application-running.png)

## CI/CD
- [GitHub Actions deployment success](./screenshots/19-github-actions-deployment-success.png)
- [Application deployed through CI/CD](./screenshots/20-cicd-deployed-application.png)

## Project Roadmap
The project is being developed in stages.

## Completed
- [x] ASP.NET Core application
- [x] Automated unit testing
- [x] Docker containerization
- [x] Terraform AWS networking
- [x] Amazon ECR
- [x] Application Load Balancer
- [x] ECS Fargate deployment
- [x] GitHub Actions CI/CD
- [x] GitHub Actions OIDC authentication
- [x] Least-privilege deployment IAM
- [x] Deployment health verification

## Planned
- [ ] Environment-aware deployments
- [ ] Improved application security
- [ ] AWS WAF
- [ ] Kubernetes / Amazon EKS deployment
- [x] Optional AWS CloudWatch monitoring dashboard and infrastructure alarms
- [ ] Application and infrastructure observability
- [ ] ECS vs EKS comparison
- [ ] Final production-style cloud-native architecture

## Technology Stack
| Category | Technologies |
|---|---|
| Application | ASP.NET Core MVC, .NET 10, C# |
| Containerization | Docker |
| Source Control | Git, GitHub |
| CI/CD | GitHub Actions |
| Cloud | AWS |
| Infrastructure as Code | Terraform |
| Container Registry | Amazon ECR |
| Container Platform | Amazon ECS Fargate |
| Load Balancing | Application Load Balancer |
| Networking | Amazon VPC, Subnets, Internet Gateway, Route Tables |
| Security | AWS IAM, Security Groups, GitHub OIDC |
| Logging | Amazon CloudWatch |
| Planned Monitoring | AWS CloudWatch (optional dashboard and alarms) |
| Planned Security | AWS WAF |
| Planned Orchestration | Amazon EKS |

## What This Project Demonstrates
This project is intended as a practical demonstration of:
- AWS cloud infrastructure
- Terraform / Infrastructure as Code
- Docker
- Amazon ECR
- Amazon ECS Fargate
- Application Load Balancing
- GitHub Actions
- OIDC-based AWS authentication
- IAM least privilege
- Linux and cloud deployment concepts
- CI/CD troubleshooting
- Cloud-native architecture
- Security-aware infrastructure design
- Monitoring and observability concepts
The implementation is intentionally incremental so that each stage can be built, tested, documented, and verified before moving to the next architectural capability.

## Project Status
## Current stage: CI/CD with AWS ECS Fargate

The application is currently deployed to AWS ECS Fargate behind an Application Load Balancer, with GitHub Actions handling automated image builds and deployments.

The next stages will extend the platform with stronger security, environment-aware deployments, Kubernetes, and monitoring to create a more complete cloud-native DevOps platform.

**Deployment note:** PostgreSQL-backed request persistence has been verified locally. Production database configuration is supported by the application, but database-dependent releases must wait until the production database, ECS secret injection, and network access are configured and verified.

## Learning Approach
This project is being developed as a progressive Cloud and DevOps learning project.

Each stage is designed around a practical engineering problem:

```text
Application
     |
     v
Containerization
     |
     v
Infrastructure as Code
     |
     v
Cloud Deployment
     |
     v
CI/CD Automation
     |
     v
Security
     |
     v
Kubernetes
     |
     v
Monitoring & Observability
```

The objective is not simply to demonstrate individual tools, but to understand how they work together to create a repeatable and maintainable cloud-native deployment platform.


## Security Hardening

Implemented and verified application-level HTTP security headers:

- `X-Content-Type-Options: nosniff`
- `Referrer-Policy: strict-origin-when-cross-origin`
- `Permissions-Policy` restricts camera, microphone, and geolocation access
- `Content-Security-Policy` restricts resource loading and form submission
- `X-Frame-Options: SAMEORIGIN`

### Verification

- Application builds successfully.
- Automated tests: 27 passed, 0 failed (latest full test run).
- Public application returned HTTP 200 OK.
- Security headers verified through the AWS Application Load Balancer.
- Existing health endpoint and ECS deployment pipeline retained.

### Security Notes

The application currently uses HTTP through the public load balancer.
HTTPS with a valid TLS certificate remains a separate implementation task.
Security headers complement, but do not replace, transport encryption,
input validation, authorization, and infrastructure security controls.

### Evidence

Project evidence includes application behavior, AWS infrastructure, CI/CD deployments, validation tests, and security verification.

- `screenshots/24-public-security-headers.png`\n\n## Input Validation and Application Security

Server-side validation is implemented for provisioning requests. The application
accepts only the configured environments, AWS regions, and deployment platforms.

### Validation Controls

- Required-field validation for provisioning request inputs
- Allowlist-based validation for environment, AWS region, and deployment platform
- Invalid submissions return the form with validation feedback
- Anti-forgery token validation on provisioning form submissions

### HTTP Security Controls

The application configures and tests these response headers:

- `X-Content-Type-Options: nosniff`
- `Referrer-Policy: strict-origin-when-cross-origin`
- `Permissions-Policy: camera=(), microphone=(), geolocation=()`
- Content Security Policy (CSP)
- `X-Frame-Options: SAMEORIGIN`

### Health Check Endpoints

The application exposes three health-check endpoints:

| Endpoint | Purpose | Healthy response |
|---|---|---|
| `/health/live` | Confirms the application process responds without checking PostgreSQL. | HTTP 200 |
| `/health/ready` | Checks application readiness, including PostgreSQL connectivity. | HTTP 200 |
| `/health` | Backward-compatible database-aware health check. | HTTP 200 |

The readiness and backward-compatible endpoints return HTTP 503 when the
database health check fails. Liveness remains independent of database
availability. Responses use JSON and include the configured HTTP security
headers.

These behaviors have been verified locally. Production database configuration
is not yet complete, so the database-dependent release has not been deployed
to ECS.

### Automated Test Results

The latest full test run passed 27 tests, covering model validation and HTTP
integration behavior, including the home page, health endpoints, security headers,
anti-forgery protection, invalid form submissions, and database failure handling.

### Day 6 Evidence

- [Provisioning validation and automated tests](./screenshots/25-validation-tests.png)
- [GitHub Actions deployment success](./screenshots/26-github-actions-success.png)
- [HTTP security headers verified](./screenshots/27-security-headers.png)

## PostgreSQL and Data Persistence

The application uses PostgreSQL to persist provisioning requests across application and database container restarts. Entity Framework Core manages database access and schema migrations.

### Database Features

- PostgreSQL 17 running locally through Docker Compose
- Persistent Docker volume for database storage
- Entity Framework Core migrations for schema management
- Provisioning request records stored with identifiers, environment, AWS region, deployment platform, status, and timestamp
- Server-side validation to prevent invalid requests from being persisted
- Database-backed request history displayed in the application dashboard

### Local Development Setup

**Prerequisites**

- Docker Engine and Docker Compose
- .NET 10 SDK
- Entity Framework Core CLI for database migrations

If the EF Core CLI is not installed, install the version matching the
application's EF Core packages:

```bash
dotnet tool install --global dotnet-ef --version 10.0.12
```

**1. Configure environment variables**

Create a local environment file from the example:

```bash
cp .env.example .env
```

Edit `.env` and set a strong local PostgreSQL password. The `.env` file is ignored by Git and must not be committed.

**2. Start PostgreSQL**

```bash
docker compose up -d postgres
docker compose ps
```

Wait until the PostgreSQL container reports a healthy status.

**3. Configure the application connection**

Load the local environment variables and configure the connection string:

```bash
set -a
source .env
set +a

export ConnectionStrings__DefaultConnection="Host=127.0.0.1;Port=5432;Database=${POSTGRES_DB};Username=${POSTGRES_USER};Password=${POSTGRES_PASSWORD}"
```

**4. Apply database migrations**

```bash
dotnet ef database update \
  --project CloudOpsProvisioner \
  --startup-project CloudOpsProvisioner
```

**5. Run the application**

```bash
dotnet run --project CloudOpsProvisioner \
  --urls http://127.0.0.1:5299
```

Open `http://localhost:5299` in your browser.

**6. Run automated tests**

In a separate terminal:

```bash
dotnet test CloudOpsProvisioner.Tests/CloudOpsProvisioner.Tests.csproj
```

The automated test suite uses an isolated in-memory database for its database-related tests, so PostgreSQL does not need to be running to execute the test suite.

### Verified Persistence

The following behaviors have been verified locally:

- PostgreSQL starts and passes its container health check.
- The database schema and EF Core migration history are present.
- Provisioning requests are stored in PostgreSQL.
- Saved requests survive a PostgreSQL container restart.
- The application dashboard displays persisted requests.
- Invalid provisioning submissions are rejected and are not saved.

### Current Scope and Next Steps

The application currently records and tracks provisioning requests; it does not yet execute Terraform plans or provision AWS infrastructure in response to a submitted request.

The local PostgreSQL setup is for development and testing. Production database configuration and database-aware health checks are implemented, but deployment remains gated on configuring the production database, ECS secret injection, and database network access.

### Production Database Configuration

The application requires a database connection setting at startup outside the
`Testing` environment. Configure it using the standard .NET environment
variable name `ConnectionStrings__DefaultConnection`; the value must be a
PostgreSQL connection string. Never put production credentials in source
control, `appsettings*.json`, the container image, or plain-text task-definition
environment values.

For ECS Fargate, store the complete connection string in AWS Secrets Manager or
an encrypted Systems Manager Parameter Store parameter and inject it through
the ECS task definition's `secrets` field:

```json
{
  "secrets": [
    {
      "name": "ConnectionStrings__DefaultConnection",
      "valueFrom": "<Secrets Manager secret ARN or SSM parameter ARN>"
    }
  ]
}
```

Grant the task execution role permission to retrieve the selected secret (and
to decrypt it when a customer-managed KMS key is used). The ECS task security
group and database security group must also allow the application task to
connect to the database. Do not log the injected setting or its component
credentials.

### Production Database Migrations

The web application does not apply migrations during startup. Keep migrations
as a controlled, serialized release step: run one migration task for a release
before updating the web service, and do not run the migration command from each
application replica. Use the same release revision and inject
`ConnectionStrings__DefaultConnection` securely into the migration runner.

The command to apply pending migrations is:

```bash
dotnet ef database update \
  --project CloudOpsProvisioner \
  --startup-project CloudOpsProvisioner
```

Run this command from a .NET SDK environment containing the application source
and EF Core CLI, with network access to PostgreSQL and the connection setting
injected as an environment variable. In production, run it as a one-off ECS
task using a dedicated migration-runner image built from the release revision;
wait for that task to succeed before deploying the application service. Do not
pass the connection string as a command-line argument, and do not enable
automatic migrations in the web service. To inspect generated SQL for review,
use:

```bash
dotnet ef migrations script \
  --project CloudOpsProvisioner \
  --startup-project CloudOpsProvisioner
```
