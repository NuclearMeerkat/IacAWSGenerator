import json
import os

def lambda_handler(event, context):
    # Routing logic for upload, browse, and like would go here
    return {
        'statusCode': 200,
        'body': json.dumps('Mobile app backend is running!')
    }
