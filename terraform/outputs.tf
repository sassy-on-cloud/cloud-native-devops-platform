output "database_endpoint" {
  description = "Private RDS PostgreSQL endpoint address, or null when the database is disabled"
  value       = var.enable_database ? aws_db_instance.database[0].address : null
}

output "database_name" {
  description = "RDS PostgreSQL database name, or null when the database is disabled"
  value       = var.enable_database ? aws_db_instance.database[0].db_name : null
}

output "database_port" {
  description = "RDS PostgreSQL port, or null when the database is disabled"
  value       = var.enable_database ? aws_db_instance.database[0].port : null
}

output "database_master_secret_arn" {
  description = "ARN of the AWS-managed RDS master secret, or null when the database is disabled; this does not expose the password"
  value       = var.enable_database ? aws_db_instance.database[0].master_user_secret[0].secret_arn : null
}

output "monitoring_dashboard_name" {
  description = "CloudWatch monitoring dashboard name, or null when monitoring is disabled"
  value       = var.enable_monitoring ? aws_cloudwatch_dashboard.monitoring[0].dashboard_name : null
}

output "monitoring_dashboard_url" {
  description = "AWS Console URL for the CloudWatch dashboard, or null when monitoring is disabled"
  value       = var.enable_monitoring ? "https://${var.aws_region}.console.aws.amazon.com/cloudwatch/home?region=${var.aws_region}#dashboards:name=${aws_cloudwatch_dashboard.monitoring[0].dashboard_name}" : null
}
