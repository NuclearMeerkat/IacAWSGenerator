import json

def upload(event, context):
    return {
        'statusCode': 200,
        'body': json.dumps('Upload successful')
    }

def browse(event, context):
    return {
        'statusCode': 200,
        'body': json.dumps('Browse successful')
    }

def like(event, context):
    return {
        'statusCode': 200,
        'body': json.dumps('Like successful')
    }
