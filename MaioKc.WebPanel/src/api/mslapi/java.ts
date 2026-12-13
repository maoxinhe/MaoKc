import { request } from '@/utils/request';
import { CLOUD_BASE } from './cloud';

export async function getJavaVersionList(os:string,arch:string){
  return await request.get<string[]>({
    url: '/query/jdk',
    baseURL: CLOUD_BASE.v3,
    params:{
      os,
      arch
    }
  });
}
